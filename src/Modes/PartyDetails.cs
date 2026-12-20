using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Potions;
using MegaCrit.Sts2.Core.Nodes.Relics;
using MegaCrit.Sts2.Core.Nodes.Screens.RunHistoryScreen;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Platform;
using MegaCrit.Sts2.Core.Runs;

namespace SpireSelect.Modes;

[HarmonyPatch(typeof(NMultiplayerPlayerExpandedState), nameof(NMultiplayerPlayerExpandedState.AfterCapstoneOpened))]
internal static class PartyDetailsPatch
{
    private static void Postfix(NMultiplayerPlayerExpandedState __instance)
    {
        var language = LocManager.Instance?.Language;
        if (language is not ("zhs" or "eng") || __instance.HasNode("SpirePartyDetails")) return;
        var undo = new Restore();
        try
        {
            if (AccessTools.Field(typeof(NMultiplayerPlayerExpandedState), "_player")?.GetValue(__instance) is not Player player) return;
            new PartyDetails(__instance, player, language == "zhs", undo).Attach();
        }
        catch (Exception e)
        {
            undo.Dispose();
            GD.PushWarning($"[Endfield-UI] Original player details retained: {e.GetType().Name}");
        }
    }
}

internal sealed partial class PartyDetails(NMultiplayerPlayerExpandedState screen, Player player, bool zh, Restore undo)
{
    private readonly int[] first = new int[3];
    private readonly Dictionary<Control, (int Section, int Index)> targets = new();
    private Control canvas = null!;
    private Control[][] buttons = null!;
    private PartyGrid[] grids = null!;
    private CollectionPortrait portrait = null!;
    private HistoryData.Card[] cards = null!;
    private string name = "", character = "";
    private Texture2D? heart;
    private NBackButton back = null!;
    private ButtonState backState;
    private Control? hot;
    private Vector2 viewport;
    private int total, drag = -1, lastHash;
    private float grab;
    private bool dirty = true, stopped;

    public void Attach()
    {
        var body = screen.GetNode<Control>("ScreenContents");
        back = screen.GetNode<NBackButton>("%BackButton");
        var groups = new[] { "%RelicContainer", "%PotionContainer", "%CardContainer" }
            .Select(path => screen.GetNode<HFlowContainer>(path)).ToArray();
        var relics = groups[0].GetChildren().Cast<NRelicBasicHolder>().ToArray();
        var potions = groups[1].GetChildren().Cast<NPotionHolder>().ToArray();
        var deck = groups[2].GetChildren().Cast<NDeckHistoryEntry>().ToArray();
        if (relics.Any(r => r.Relic.Icon.Texture == null) || potions.Any(p => p.Potion?.Image.Texture == null))
            throw new InvalidOperationException("Missing inventory textures");
        buttons = [relics, potions, deck];
        cards = HistoryData.ReadCards(deck);
        total = cards.Sum(c => c.Amount);
        grids = PartyLayout.Sections(relics.Length, potions.Length, deck.Length);
        name = PlatformUtil.GetPlayerNameRaw(RunManager.Instance.NetService.Platform, player.NetId);
        character = player.Character.Title.GetFormattedText();
        heart = NRun.Instance?.GlobalUi.TopBar.Hp.GetNodeOrNull<TextureRect>("HpIcon")?.Texture;
        canvas = new Control { Name = "SpirePartyDetails", MouseFilter = Control.MouseFilterEnum.Ignore };
        undo.Remember(canvas, () => { canvas.Hide(); canvas.QueueFree(); });
        screen.AddChild(canvas);
        if (canvas.GetParent() != screen) throw new InvalidOperationException("Cannot mount player details");
        canvas.Size = PartyLayout.Size;
        portrait = new CollectionPortrait(canvas);
        undo.Remember(canvas, portrait.Dispose);
        portrait.SetBounds(PartyLayout.Portrait);
        portrait.Show(player.Character);
        undo.Fade(body);
        undo.Fade(back);
        // Restore the enabled position on fallback, not the pre-animation hidden position.
        if (AccessTools.Field(typeof(NBackButton), "_showPos")?.GetValue(back) is Vector2 shown)
            undo.Remember(back, () => { if (back.IsEnabled) back.Position = shown; });
        undo.Geometry(back);
        // The back button animates towards the screen edge on Enable, after the stock page opens.
        // Its click area belongs inside the footer throughout this screen's lifetime.
        if (AccessTools.Field(typeof(NBackButton), "_moveTween")?.GetValue(back) is Tween tween && tween.IsValid())
            tween.Kill();
        back.PivotOffset = Vector2.Zero;
        // An invisible stock heading must never intercept the new rows. Keep the original
        // children in their groups so the game's tooltip, inspect and cancel paths stay intact.
        var behavior = body.MouseBehaviorRecursive;
        undo.Remember(body, () => body.MouseBehaviorRecursive = behavior);
        body.MouseBehaviorRecursive = Control.MouseBehaviorRecursiveEnum.Disabled;
        BindRows();
        foreach (var group in groups)
        {
            group.SortChildren += Invalidate;
            group.ItemRectChanged += Invalidate;
            undo.Remember(group, () =>
            {
                group.SortChildren -= Invalidate;
                group.ItemRectChanged -= Invalidate;
                if (group.IsInsideTree()) group.QueueSort();
            });
        }
        var tree = screen.GetTree();
        tree.ProcessFrame += Tick;
        undo.Remember(tree, () => tree.ProcessFrame -= Tick);
        screen.GuiInput += Input;
        screen.TreeExiting += Stop;
        undo.Remember(screen, () => { screen.GuiInput -= Input; screen.TreeExiting -= Stop; });
        canvas.Draw += Draw;
        undo.Remember(canvas, () => canvas.Draw -= Draw);
        Refresh();
        canvas.QueueRedraw();
    }

    private void BindRows()
    {
        var rows = new List<Control[]>();
        for (int section = 0; section < grids.Length; section++)
        {
            var items = buttons[section];
            for (int i = 0; i < items.Length; i++) targets.Add(items[i], (section, i));
            rows.AddRange(items.Chunk(grids[section].Columns));
        }
        for (int r = 0; r < rows.Count; r++)
        {
            var row = rows[r];
            var above = rows[Math.Max(0, r - 1)];
            var below = rows[Math.Min(rows.Count - 1, r + 1)];
            for (int i = 0; i < row.Length; i++)
            {
                var b = row[i];
                undo.Geometry(b);
                var behavior = b.MouseBehaviorRecursive;
                var left = b.FocusNeighborLeft;
                var right = b.FocusNeighborRight;
                var up = b.FocusNeighborTop;
                var down = b.FocusNeighborBottom;
                undo.Remember(b, () =>
                {
                    b.MouseBehaviorRecursive = behavior;
                    b.FocusNeighborLeft = left; b.FocusNeighborRight = right;
                    b.FocusNeighborTop = up; b.FocusNeighborBottom = down;
                    b.GuiInput -= Input;
                });
                b.GuiInput += Input;
                b.PivotOffset = Vector2.Zero;
                var links = CollectionLayout.Neighbors(i, row.Length, above.Length, below.Length);
                b.FocusNeighborLeft = row[links.Left].GetPath();
                b.FocusNeighborRight = row[links.Right].GetPath();
                b.FocusNeighborTop = above[links.Up].GetPath();
                b.FocusNeighborBottom = below[links.Down].GetPath();
            }
        }
    }

    private void Invalidate() => dirty = true;
    private void Stop() { stopped = true; undo.Dispose(); }
    private void Fail(Exception e)
    {
        Stop();
        GD.PushWarning($"[Endfield-UI] Restored player details: {e.GetType().Name}");
    }

    private void Input(InputEvent input)
    {
        if (stopped) return;
        try
        {
            if (!ActiveScreenContext.Instance.IsCurrent(screen)) return;
            var mouse = canvas.GetLocalMousePosition();
            if (input is InputEventMouseMotion && drag >= 0)
            {
                Scroll(drag, grids[drag].Drag(mouse.Y - grab));
                screen.AcceptEvent();
            }
            if (input is not InputEventMouseButton e) return;
            if (!e.Pressed) { if (e.ButtonIndex == MouseButton.Left) drag = -1; return; }
            for (int i = 0; i < grids.Length; i++)
            {
                var grid = grids[i];
                if (grid.Last == 0) continue;
                if (e.ButtonIndex == MouseButton.Left && grid.Track.HasPoint(mouse))
                {
                    drag = i;
                    grab = mouse.Y - grid.ThumbY(first[i]);
                    if (grab < 0 || grab > grid.ThumbHeight) grab = grid.ThumbHeight / 2;
                    Scroll(i, grid.Drag(mouse.Y - grab));
                }
                else if (grid.Window.HasPoint(mouse) && e.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
                    Scroll(i, first[i] + (e.ButtonIndex == MouseButton.WheelDown ? 1 : -1));
                else continue;
                screen.AcceptEvent();
                break;
            }
        }
        catch (Exception e) { Fail(e); }
    }

    private void Scroll(int section, int value)
    {
        int next = grids[section].Start(value);
        if (first[section] == next) return;
        first[section] = next;
        AlignTargets();
        canvas.QueueRedraw();
    }

    private void Tick()
    {
        if (stopped) return;
        try { if (screen.IsVisibleInTree()) Refresh(); }
        catch (Exception e) { Fail(e); }
    }

    private void Refresh()
    {
        if (screen.Size.X <= 0 || screen.Size.Y <= 0) return;
        if (screen.Size != viewport)
        {
            viewport = screen.Size;
            canvas.Position = PartyLayout.Origin(viewport);
            canvas.Scale = Vector2.One * PartyLayout.Scale(viewport);
            dirty = true;
        }
        portrait.Align(new(243, 29), .49f);
        bool current = ActiveScreenContext.Instance.IsCurrent(screen);
        bool directional = current && NControllerManager.Instance?.IsUsingDirectionalNavigation == true;
        var view = screen.GetViewport();
        if (directional && buttons[0].Length == 0 && view.GuiGetFocusOwner() == null)
            (buttons[1].FirstOrDefault() ?? buttons[2].FirstOrDefault())?.GrabFocus();
        hot = !current ? null : directional ? view.GuiGetFocusOwner() : view.GuiGetHoveredControl();
        while (hot != null && hot != back && !targets.ContainsKey(hot)) hot = hot.GetParent() as Control;
        if (directional && hot != null && targets.TryGetValue(hot, out var focus))
            Scroll(focus.Section, grids[focus.Section].Start(first[focus.Section], focus.Index));
        if (!current || !Godot.Input.IsMouseButtonPressed(MouseButton.Left)) drag = -1;
        backState = backState.Step(back.IsEnabled, hot == back, current && ButtonPatch.Pressed(back),
            (float)screen.GetProcessDeltaTime(), ButtonPatch.Motion);
        var hp = player.Creature;
        int hash = HashCode.Combine(hot, backState, hp.CurrentHp, hp.MaxHp, hp.HpDisplay, NControllerManager.Instance?.InputType, back.IsEnabled);
        if (hash != lastHash) { lastHash = hash; canvas.QueueRedraw(); }
        Place(back, PartyLayout.Back, canvas.GetTransform());
        if (!dirty) return;
        AlignTargets();
    }

    private void AlignTargets()
    {
        dirty = false;
        for (int section = 0; section < grids.Length; section++)
        {
            var items = buttons[section];
            if (items.Length == 0) continue;
            var local = items[0].GetParent<Control>().GetGlobalTransform().AffineInverse() * canvas.GetGlobalTransform();
            for (int i = 0; i < items.Length; i++)
            {
                var box = grids[section].Cell(i, first[section]);
                var button = items[i];
                button.MouseBehaviorRecursive = box.HasArea() ? Control.MouseBehaviorRecursiveEnum.Enabled : Control.MouseBehaviorRecursiveEnum.Disabled;
                // A controller focus event opens the native tooltip before the next frame.
                // Park hidden targets at the edge where they will appear, with mouse input disabled.
                if (!box.HasArea()) box = grids[section].Cell(i, grids[section].Start(first[section], i));
                Place(button, box, local);
            }
        }
    }

    private static void Place(Control button, Rect2 box, Transform2D local)
    {
        var pos = local * box.Position;
        var scale = box.Size * local.Scale / button.Size.Max(Vector2.One);
        if (!button.Scale.IsEqualApprox(scale)) button.Scale = scale;
        if (!button.Position.IsEqualApprox(pos)) button.Position = pos;
    }
}
