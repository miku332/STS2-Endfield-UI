using Godot;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.ModdingScreen;

namespace SpireSelect.Settings;

// The original list, scrollbar, tickboxes and footer buttons remain the input targets.
internal sealed partial class ModdingView(NModdingScreen screen, bool zh, Action close) : IDisposable
{
    private sealed record Row(NModMenuRow Node, NTickbox Tick, TextureRect Icon, Control Hint, Control Highlight, string Title);
    private readonly Restore restore = new();
    private readonly Control border = screen.GetNode<Control>("ModsBorder");
    private readonly NScrollableContainer scroll = screen.GetNode<NScrollableContainer>("%ModsScrollContainer");
    private readonly VBoxContainer content = screen.GetNode<VBoxContainer>("ModsBorder/ModsScrollContainer/Mask/Content");
    private readonly Control info = screen.GetNode<Control>("%ModInfoContainer");
    private readonly Control warning = screen.GetNode<Control>("%PendingChangesLabel");
    private readonly NBackButton back = screen.GetNode<NBackButton>("BackButton");
    private readonly NModMenuButton get = screen.GetNode<NModMenuButton>("%GetModsButton");
    private readonly NModMenuButton create = screen.GetNode<NModMenuButton>("%MakeModsButton");
    private readonly SceneTree tree = screen.GetTree();
    private Control canvas = null!, list = null!;
    private ModDetails details = null!;
    private Row[] rows = [];
    private NModMenuRow? selected;
    private ModdingLayout layout;
    private Vector2 size;
    private ButtonState backState;
    private bool disposed, aligning, dirty = true;
    private int frameHash;

    public void Attach()
    {
        var mask = content.GetParent<Control>();
        foreach (var node in new Control[] { back, border, scroll, scroll.Scrollbar, create, get, content })
            restore.Geometry(node);
        foreach (var node in new[] { border, back, info, warning }) restore.Fade(node);
        if (NGame.Instance?.MainMenu?.GetNodeOrNull<Label>("ReleaseInfo") is { } release) restore.Fade(release);
        foreach (var node in new[] { info, warning, border.GetNode<Control>("InstalledModsTitle") })
        {
            var old = node.MouseBehaviorRecursive;
            restore.Remember(node, () => node.MouseBehaviorRecursive = old);
            node.MouseBehaviorRecursive = Control.MouseBehaviorRecursiveEnum.Disabled;
        }
        var clip = mask.ClipContents;
        restore.Remember(mask, () => mask.ClipContents = clip);
        mask.ClipContents = true;
        var gap = content.GetThemeConstant("separation");
        restore.Remember(content, () => content.AddThemeConstantOverride("separation", gap));
        content.AddThemeConstantOverride("separation", 4);
        back.PivotOffset = border.PivotOffset = Vector2.Zero;
        canvas = new Control { Name = "SpireModding", MouseFilter = Control.MouseFilterEnum.Ignore };
        screen.AddChild(canvas);
        restore.Remember(canvas, () => { canvas.Hide(); canvas.QueueFree(); });
        list = new Control { ClipContents = true, MouseFilter = Control.MouseFilterEnum.Ignore };
        canvas.AddChild(list);
        details = new ModDetails(canvas, zh);
        canvas.Draw += Guarded(Paint);
        list.Draw += Guarded(PaintRows);
        content.ChildOrderChanged += Invalidate;
        content.ItemRectChanged += Moved;
        content.SortChildren += list.QueueRedraw;
        var update = Guarded(Refresh);
        tree.ProcessFrame += update;
        restore.Remember(tree, () => tree.ProcessFrame -= update);
        RenderingServer.FramePreDraw += Align;
        Resize();
        ReadRows();
        GD.Print($"[Endfield-UI] Mod settings ready ({rows.Length})");
    }

    private void Invalidate() => dirty = true;

    private void ReadRows()
    {
        rows = content.GetChildren().Where(n => !n.IsQueuedForDeletion()).Select(n =>
        {
            if (n is not NModMenuRow row || row.Mod == null) throw new InvalidOperationException("Unknown mod row");
            return new Row(row, row.GetNode<NTickbox>("Tickbox"), row.GetNode<TextureRect>("PlatformIcon"),
                row.GetNode<Control>("%HotkeyIcon"), row.GetNode<Control>("SelectionHighlight"),
                row.GetNode<RichTextLabel>("Title").GetParsedText());
        }).ToArray();
        if (selected != null && !rows.Any(r => r.Node == selected))
        {
            selected = null;
            details.Clear();
        }
        dirty = false;
        FitList();
        list.QueueRedraw();
        canvas.QueueRedraw();
    }

    public void Select(NModMenuRow row) => Guard(() =>
    {
        if (row.Mod == null) return;
        selected = row;
        details.Fill(row.Mod, info.GetNode<TextureRect>("ModImage").Texture);
        list.QueueRedraw();
        canvas.QueueRedraw();
    });

    private static void Place(Control node, Rect2 box)
    {
        if (!node.Size.IsEqualApprox(box.Size)) node.Size = box.Size;
        if (!node.Position.IsEqualApprox(box.Position)) node.Position = box.Position;
    }

    private void Resize()
    {
        size = screen.Size;
        if (size.X <= 0 || size.Y <= 0) throw new InvalidOperationException("Invalid mod settings viewport");
        layout = new(size.X, size.Y);
        canvas.Size = border.Size = new(1920, layout.Page.Height);
        canvas.Scale = border.Scale = Vector2.One * layout.Page.Scale;
        canvas.Position = border.Position = new(layout.Left * layout.Page.Scale, 0);
        Place(scroll, layout.List);
        Place(list, layout.List);
        Place(scroll.Scrollbar, new(layout.Track.Position - layout.List.Position, layout.Track.Size));
        Place(create, layout.Create);
        Place(get, layout.Get);
        Place(details.View, layout.Details);
        FitList();
        canvas.QueueRedraw();
        list.QueueRedraw();
    }

    private void FitList()
    {
        content.Size = new(layout.List.Size.X, content.GetMinimumSize().Y);
        Moved();
        scroll.UpdatePadding();
        if (!scroll.Scrollbar.Visible) scroll.InstantlyScrollToTop();
    }

    // Native dragging runs after ProcessFrame. Clip the hit targets and redraw on the same move.
    private void Moved()
    {
        if (disposed || aligning || size.Y <= 0) return;
        aligning = true;
        try
        {
            var pos = content.Position;
            float y = layout.ScrollY(pos.Y, content.Size.Y);
            if (pos.Y != y) content.Position = new(pos.X, y);
            list.QueueRedraw();
        }
        catch (Exception e) { Fail(e); }
        finally { aligning = false; }
    }

    private void Align()
    {
        if (disposed || !screen.IsVisibleInTree()) return;
        try
        {
            // NBackButton animates its global position and scale independently of the submenu.
            back.Scale = canvas.Scale;
            Place(back, new(canvas.Position + layout.Back.Position * layout.Page.Scale, layout.Back.Size));
        }
        catch (Exception e) { Fail(e); }
    }

    private void Refresh()
    {
        if (!screen.IsVisibleInTree()) return;
        if (!size.IsEqualApprox(screen.Size)) Resize();
        if (dirty) ReadRows();
        if (!Mathf.IsEqualApprox(content.Size.Y, content.GetMinimumSize().Y)) FitList();
        backState = backState.Step(back.IsEnabled, ButtonPatch.Focused(back), ButtonPatch.Pressed(back),
            (float)screen.GetProcessDeltaTime(), ButtonPatch.Motion);
        var hash = new HashCode();
        hash.Add(backState); hash.Add(back.IsEnabled); hash.Add(warning.Visible);
        hash.Add(ButtonPatch.Focused(create)); hash.Add(ButtonPatch.Focused(get));
        hash.Add(ButtonPatch.Pressed(create)); hash.Add(ButtonPatch.Pressed(get));
        hash.Add(scroll.Scrollbar.Visible); hash.Add(scroll.Scrollbar.Value); hash.Add(content.Position.Y);
        hash.Add(content.Size.Y); hash.Add(details.Height);
        foreach (var row in rows)
        {
            hash.Add(row.Node.Position.Y); hash.Add(row.Tick.IsTicked); hash.Add(row.Hint.Visible);
            hash.Add(row.Highlight.Modulate.A); hash.Add(ButtonPatch.Focused(row.Tick));
        }
        int key = hash.ToHashCode();
        if (frameHash == key) return;
        frameHash = key;
        canvas.QueueRedraw();
        list.QueueRedraw();
    }

    private Action Guarded(Action action) => () => Guard(action);

    private void Guard(Action action)
    {
        if (disposed) return;
        try { action(); }
        catch (Exception e) { Fail(e); }
    }

    private void Fail(Exception e)
    {
        close();
        GD.PushWarning($"[Endfield-UI] Restored original mod settings: {e.GetType().Name}");
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        RenderingServer.FramePreDraw -= Align;
        if (GodotObject.IsInstanceValid(content))
        {
            content.ChildOrderChanged -= Invalidate;
            content.ItemRectChanged -= Moved;
            if (GodotObject.IsInstanceValid(list)) content.SortChildren -= list.QueueRedraw;
        }
        restore.Dispose();
    }
}
