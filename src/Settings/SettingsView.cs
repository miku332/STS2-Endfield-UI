using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Nodes.Screens.Settings;

namespace SpireSelect.Settings;

internal sealed partial class SettingsView : IDisposable
{
    private static readonly string[] Names = ["General", "Graphics", "Sound", "Input"];
    private readonly Restore restore = new();
    private readonly SceneTree tree;
    private readonly NSettingsScreen screen;
    private readonly NScrollableContainer scroll;
    private readonly Control mask, clip, manager, listening;
    private readonly NBackButton back;
    private readonly Dictionary<NSettingsTab, NSettingsPanel> registered;
    private readonly NSettingsTab[] stock;
    private NSettingsTab[] tabs = [];
    private NSettingsPanel[] panels = [];
    private string[] titles = [];
    private Control navigation = null!;
    private readonly NSlider master;
    private readonly NButton[] resets;
    private readonly bool zh, inRun;
    private Control canvas = null!, volume = null!, reset = null!, art = null!;
    private SettingsLayout layout;
    private ButtonState backState;
    private Vector2 mouse;
    private int active = -1, frameHash;
    private bool disposed, dragging, directional;
    private bool Blocked => NModalContainer.Instance?.OpenModal != null || listening.IsVisibleInTree();
    private NButton? Reset => active is 0 or 1 ? resets[active] : null;

    public SettingsView(NSettingsScreen owner, bool chinese)
    {
        screen = owner;
        inRun = owner.GetParent() is NRunSubmenuStack;
        zh = chinese;
        tree = screen.GetTree();
        manager = screen.GetNode<Control>("SettingsTabManager");
        scroll = screen.GetNode<NScrollableContainer>("ScrollContainer");
        mask = scroll.GetNode<Control>("Mask");
        clip = mask.GetNode<Control>("Clipper");
        back = screen.GetNode<NBackButton>("BackButton");
        stock = Names.Select(name => manager.GetNode<NSettingsTab>(name)).ToArray();
        registered = AccessTools.Field(typeof(NSettingsTabManager), "_tabs")?.GetValue(manager)
            as Dictionary<NSettingsTab, NSettingsPanel> ?? throw new InvalidOperationException("Missing settings tab registry");
        ReadTabs();
        master = panels[2].Content.GetNode<NSlider>("MasterVolume/MasterVolumeSlider/Slider");
        listening = panels[3].GetNode<Control>("ListeningPrompt");
        resets = [panels[0].Content.GetNode<NButton>("ResetGameplay/ResetGameplayButton"),
            panels[1].Content.GetNode<NButton>("ResetGraphics/ResetGraphicsButton")];
    }

    private void ReadTabs()
    {
        // Keep stock indices stable. Pair foreign controls by registration, never by sibling order.
        tabs = [.. stock, .. registered.Keys.Where(t => !stock.Contains(t))];
        if (tabs.Length > SettingsLayout.MaxTabs || stock.Any(t => !registered.ContainsKey(t)))
            throw new InvalidOperationException("Unsupported settings registry");
        panels = tabs.Select(t => registered[t]).ToArray();
        titles = tabs.Select(t => t.GetNodeOrNull<Label>("Label")?.Text ?? "").ToArray();
        for (int i = 0; i < titles.Length; i++)
            if (string.IsNullOrWhiteSpace(titles[i])) titles[i] = i < stock.Length ? Names[i] : $"Mod {i + 1 - stock.Length}";
    }

    private void BuildNavigation(Control hits)
    {
        if (navigation != null) { navigation.Hide(); navigation.QueueFree(); }
        navigation = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        hits.AddChild(navigation);
        var design = new SettingsLayout(1920, 1080, inRun);
        for (int i = 0; i < tabs.Length; i++)
        {
            var tab = tabs[i];
            Shortcut(navigation, design.Tab(i, tabs.Length), () =>
            {
                if (tab.IsEnabled && tab.IsVisibleInTree()) tab.ForceTabPressed();
            });
        }
    }

    private Control Layer(Control parent, Action<Control> paint, string name, int index = -1)
    {
        var c = new Control { Name = name, MouseFilter = Control.MouseFilterEnum.Ignore };
        parent.AddChild(c);
        restore.Remember(c, () => { c.Hide(); c.QueueFree(); });
        if (index >= 0) parent.MoveChild(c, index);
        c.Draw += () =>
        {
            if (disposed) return;
            try { paint(c); }
            catch (Exception e) { Fail(e); }
        };
        return c;
    }

    public void Attach()
    {
        canvas = Layer(screen, Paint, "SpireSettings", 0);
        art = Layer(canvas, PaintArt, "Blueprint");
        art.ClipContents = true;
        // Keep the skin inside a fixed viewport behind the live controls and their popups.
        options = Layer(clip, PaintOptions, "OptionSkin", 0);
        var filter = manager.MouseBehaviorRecursive;
        restore.Remember(manager, () => manager.MouseBehaviorRecursive = filter);
        manager.MouseBehaviorRecursive = Control.MouseBehaviorRecursiveEnum.Disabled;
        restore.Fade(manager);
        if (NGame.Instance?.MainMenu?.GetNodeOrNull<Label>("ReleaseInfo") is { } release)
            restore.Fade(release);
        if (!inRun)
        {
            restore.Geometry(back);
            back.PivotOffset = Vector2.Zero;
            restore.Fade(back);
        }
        restore.Geometry(clip);
        restore.Geometry(scroll.Scrollbar);
        foreach (var item in scroll.Scrollbar.GetChildren().OfType<CanvasItem>()) restore.Fade(item);
        // The stock list has two nested gradient masks. Keep only the rectangular clipper.
        var outerClip = scroll.ClipChildren;
        restore.Remember(scroll, () => scroll.ClipChildren = outerClip);
        scroll.ClipChildren = CanvasItem.ClipChildrenMode.Disabled;
        var color = mask.SelfModulate;
        var clipping = mask.ClipChildren;
        restore.Remember(mask, () => { mask.SelfModulate = color; mask.ClipChildren = clipping; });
        mask.ClipChildren = CanvasItem.ClipChildrenMode.Disabled;
        mask.SelfModulate = Colors.Transparent;
        restore.Remember(scroll, () => scroll.UpdatePadding(20, 30));
        foreach (var panel in panels.Take(stock.Length)) BindPanel(panel);
        var toast = screen.GetNode<Control>("Toast");
        StyleToast(toast);
        var hits = Layer(screen, _ => { }, "SettingsShortcuts", toast.GetIndex());
        BuildNavigation(hits);
        volume = Shortcut(hits, default, null);
        volume.GuiInput += AdjustVolume;
        reset = Shortcut(hits, default, () =>
        {
            if (Reset is { IsEnabled: true } button && button.IsVisibleInTree()) button.ForceClick();
        });
        reset.Visible = false;
        tree.ProcessFrame += Update;
        RenderingServer.FramePreDraw += Align;
        RefreshSize();
        GD.Print($"[Endfield-UI] Settings bound: {rows.Count} options");
    }

    private Control Shortcut(Control parent, Rect2 box, Action? invoke)
    {
        var hit = new Control { Position = box.Position, Size = box.Size, MouseDefaultCursorShape = Control.CursorShape.PointingHand };
        parent.AddChild(hit);
        if (invoke == null) return hit;
        bool held = false;
        hit.GuiInput += e =>
        {
            if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left } click) return;
            if (click.Pressed && !Blocked && PopupOpen)
            {
                held = false;
                menus.First(d => d.Popup.IsVisibleInTree()).Button.ForceClick();
                return;
            }
            bool wasHeld = held;
            held = click.Pressed && !Blocked && !PopupOpen;
            if (!click.Pressed && wasHeld && !disposed && !Blocked && !PopupOpen && hit.GetRect().HasPoint(click.Position + hit.Position))
                invoke();
        };
        return hit;
    }

    private void AdjustVolume(InputEvent e)
    {
        if (disposed || Blocked || PopupOpen) { dragging = false; return; }
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } click) dragging = click.Pressed;
        if (dragging && e is InputEventMouse m && Input.IsMouseButtonPressed(MouseButton.Left))
            master.Value = master.MinValue + SettingsLayout.Fraction(m.Position.X, volume.Size.X) * (master.MaxValue - master.MinValue);
    }

    private static void Place(Control c, Rect2 r, float scale = 1)
    {
        var factor = Vector2.One * scale;
        if (!c.Scale.IsEqualApprox(factor)) c.Scale = factor;
        if (!c.Size.IsEqualApprox(r.Size)) c.Size = r.Size;
        if (!c.Position.IsEqualApprox(r.Position)) c.Position = r.Position;
    }

    private void RefreshSize()
    {
        var size = screen.Size;
        if (size.X <= 0 || size.Y <= 0) throw new InvalidOperationException("Empty settings viewport");
        layout = new(size.X, size.Y, inRun);
        var page = layout.Page;
        Place(canvas, new(Vector2.Zero, new(page.Width, page.Height)), page.Scale);
        float artTop = layout.ArtTop(tabs.Length);
        Place(art, new(layout.Left, artTop, 543, page.BarTop - artTop));
        Place(clip, new(layout.List.Position * page.Scale, layout.List.Size), page.Scale);
        Place(options, new(Vector2.Zero, layout.List.Size));
        options.QueueRedraw();
        Place(scroll.Scrollbar, new(layout.Scrollbar.Position * page.Scale, layout.Scrollbar.Size), page.Scale);
        Place(volume.GetParent<Control>(), new(new Vector2(layout.Left * page.Scale, 0), new(1920, page.Height)), page.Scale);
        Place(volume, new(layout.Volume.Position - new Vector2(layout.Left, 0), layout.Volume.Size));
        Place(reset, new(layout.Reset.Position - new Vector2(layout.Left, 0), layout.Reset.Size));
        canvas.QueueRedraw();
        art.QueueRedraw();
    }

    private void Align()
    {
        if (disposed || !screen.IsVisibleInTree()) return;
        try
        {
            if (!inRun) Place(back, new(layout.Back.Position * layout.Page.Scale, layout.Back.Size), layout.Page.Scale);
            AlignDropdowns();
        }
        catch (Exception e) { Fail(e); }
    }

    private void Update()
    {
        if (disposed || !screen.IsVisibleInTree()) return;
        try
        {
            bool changed = !(canvas.Size * canvas.Scale).IsEqualApprox(screen.Size);
            if (registered.Count != tabs.Length)
            {
                ReadTabs();
                BuildNavigation(volume.GetParent<Control>());
                active = -1;
                changed = true;
            }
            if (changed) RefreshSize();
            int next = Array.FindIndex(panels, p => p.Visible);
            if (next < 0) return;
            var panel = panels[next];
            bool switched = next != active;
            active = next;
            if (switched) options.QueueRedraw();
            // Foreign panels own their layout, scroll padding and lazy population.
            if (active < stock.Length)
            {
                float h = panel.Content.GetMinimumSize().Y;
                var target = new Vector2(layout.List.Size.X, h);
                if (!panel.Size.IsEqualApprox(target)) { panel.Size = target; changed = true; }
                if (changed || switched)
                {
                    scroll.UpdatePadding(0, h > clip.Size.Y ? SettingsLayout.BottomPadding : 0);
                    if (h <= clip.Size.Y || (switched && panel.Position.Y >= 0)) scroll.InstantlyScrollToTop();
                    AlignList(panel);
                }
            }
            if (!Input.IsMouseButtonPressed(MouseButton.Left)) dragging = false;
            reset.Visible = Reset is { IsEnabled: true } b && b.IsVisibleInTree();
            directional = !Blocked && NControllerManager.Instance?.IsUsingDirectionalNavigation == true;
            mouse = Blocked || directional || PopupOpen ? new(-1, -1) : canvas.GetLocalMousePosition();
            if (!inRun)
                backState = backState.Step(back.IsEnabled, directional ? back.HasFocus() : layout.Back.HasPoint(mouse),
                    ButtonPatch.Pressed(back), (float)screen.GetProcessDeltaTime(), ButtonPatch.Motion);
            var hash = new HashCode();
            hash.Add(active); hash.Add(backState); hash.Add(back.IsEnabled); hash.Add(reset.Visible);
            hash.Add(layout.Reset.HasPoint(mouse)); hash.Add(layout.Volume.HasPoint(mouse));
            for (int i = 0; i < tabs.Length; i++) hash.Add(layout.Tab(i, tabs.Length).HasPoint(mouse));
            hash.Add(master.Value); hash.Add(dragging); hash.Add(scroll.Scrollbar.Visible); hash.Add(scroll.Scrollbar.Value);
            hash.Add(NControllerManager.Instance?.InputType); hash.Add(directional); hash.Add(panel.Size);
            int key = hash.ToHashCode();
            if (changed || frameHash != key) canvas.QueueRedraw();
            frameHash = key;
            if (active < stock.Length) UpdateOptions(panel);
            Align();
        }
        catch (Exception e) { Fail(e); }
    }

    private void Fail(Exception e)
    {
        Dispose();
        GD.PushWarning($"[Endfield-UI] Settings restored: {e.GetType().Name}");
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        tree.ProcessFrame -= Update;
        RenderingServer.FramePreDraw -= Align;
        restore.Dispose();
    }
}
