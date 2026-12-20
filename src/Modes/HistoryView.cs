using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.RunHistoryScreen;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;

namespace SpireSelect.Modes;

internal sealed partial class HistoryView : SubmenuView
{
    private readonly NRunHistory history;
    private readonly NScrollableContainer scroll;
    private readonly Control content, invalid;
    private readonly NButton share;
    private readonly NRunHistoryArrowButton older, newer;
    private readonly Restore bindings = new();
    private readonly List<(Control Node, Rect2 Box, bool Fixed)> targets = [];
    private readonly List<string> names;
    private readonly System.Reflection.FieldInfo indexField = Field("_index");
    private readonly System.Reflection.FieldInfo runField = Field("_history");
    private readonly System.Reflection.FieldInfo selectedField = Field("_selectedPlayerIcon");
    private static System.Reflection.FieldInfo Field(string name) =>
        AccessTools.Field(typeof(NRunHistory), name) ?? throw new MissingFieldException(name);

    private HistoryData? data;
    private int index = -1;
    private bool dirty = true, align = true, showQuote;
    private float measured = -1, lastOffset = float.NaN;
    private Control window = null!, paper = null!, result = null!;
    private CollectionPortrait portrait = null!;
    private Control? hot;
    private int detail;
    private HistoryLayout Page => new(layout, data?.Acts.Length ?? 0, data?.Relics.Length ?? 0, data?.Cards.Length ?? 0);
    private float Offset => -content.Position.Y / layout.Page.Scale;
    protected override int Count => names.Count;
    protected override Rect2 BackBox => new CollectionLayout(layout).Back;

    public HistoryView(NRunHistory screen, bool zh) : base(screen, zh)
    {
        history = screen;
        scroll = screen.GetNode<NScrollableContainer>("ScreenContents");
        content = scroll.GetNode<Control>("Content");
        older = screen.GetNode<NRunHistoryArrowButton>("LeftArrow");
        newer = screen.GetNode<NRunHistoryArrowButton>("RightArrow");
        invalid = screen.GetNode<Control>("%OutOfDateVisual");
        share = screen.GetNode<NButton>("ShareButton");
        names = (List<string>)Field("_runNames").GetValue(screen)!;
        if (names.Count == 0 || share.IsEnabled)
            throw new InvalidOperationException("Unsupported history controls");
    }

    protected override void Mount()
    {
        portrait = new CollectionPortrait(canvas);
        restore.Remember(canvas, portrait.Dispose);
        result = Layer(canvas, "HistoryOutcome", PaintOutcome);
        window = new Control { Name = "HistoryWindow", ClipContents = true, MouseFilter = Control.MouseFilterEnum.Ignore };
        canvas.AddChild(window);
        paper = Layer(window, "HistoryList", PaintList);

        foreach (var node in new Control[] { older, newer, scroll.Scrollbar, content, invalid, share })
            restore.Fade(node);
        foreach (var node in new Control[] { older, newer, scroll.Scrollbar, content, scroll })
            restore.Geometry(node);
        var behavior = content.MouseBehaviorRecursive;
        var barMin = scroll.Scrollbar.CustomMinimumSize;
        var clip = scroll.ClipContents;
        var shareFilter = share.MouseFilter;
        restore.Remember(scroll, () =>
        {
            bindings.Dispose();
            content.MouseBehaviorRecursive = behavior;
            scroll.ClipContents = clip;
            share.MouseFilter = shareFilter;
            scroll.Scrollbar.CustomMinimumSize = barMin;
            scroll.UpdatePadding(0, 25);
            scroll.InstantlyScrollToTop();
        });
        share.MouseFilter = Control.MouseFilterEnum.Ignore;
        scroll.Scrollbar.CustomMinimumSize = Vector2.Zero;
        // Keep the game's buttons in their own containers. Only the painted list is clipped:
        // players are still children of Content but live in the fixed header.
        scroll.ClipContents = false;
        content.MouseBehaviorRecursive = Control.MouseBehaviorRecursiveEnum.Disabled;
        foreach (var path in new[] { "%PlayerIconContainer", "%PotionHolders", "%BadgeContainer",
            "%RelicsContainer", "%CardContainer" })
        {
            var group = screen.GetNode<Control>(path);
            group.ChildOrderChanged += Invalidate;
            restore.Remember(group, () => group.ChildOrderChanged -= Invalidate);
        }
    }

    private Control Layer(Control parent, string name, Action paint)
    {
        var layer = new Control { Name = name, MouseFilter = Control.MouseFilterEnum.Ignore };
        parent.AddChild(layer);
        layer.Draw += () =>
        {
            try { if (data != null && !dirty) paint(); }
            catch (Exception e) { Fail(e); }
        };
        return layer;
    }

    private void Invalidate() => dirty = true;
    private void Realign() => align = true;

    protected override void Refresh(Vector2 mouse, bool resized, ref HashCode hash)
    {
        int active = (int)indexField.GetValue(history)!;
        var selected = selectedField.GetValue(history) as NRunHistoryPlayerIcon;
        if (dirty || index != active || (!invalid.Visible && selected != data?.Selected) || invalid.Visible != (data == null))
        {
            dirty = false;
            index = active;
            data = invalid.Visible ? null : new HistoryData(history,
                (RunHistory)runField.GetValue(history)!, selected ?? throw new InvalidOperationException("No history player"));
            result.Visible = window.Visible = portrait.Visible = data != null;
            if (data != null) portrait.Show(SaveUtil.CharacterOrDeprecated(data.Selected.Player.Character));
            scroll.InstantlyScrollToTop();
            resized = true;
        }
        if (resized) Arrange();
        var viewport = screen.GetViewport();
        if (directional && data != null && viewport.GuiGetFocusOwner() == null &&
            ActiveScreenContext.Instance.IsCurrent(history))
        {
            Control? first = data.Acts.FirstOrDefault(a => a.Points.Length > 0)?.Points[0].Button;
            (first ?? data.Selected).GrabFocus();
        }
        Control? hovered = directional ? viewport.GuiGetFocusOwner() : viewport.GuiGetHoveredControl();
        while (hovered != null && hovered != screen && hovered is not NClickableControl)
            hovered = hovered.GetParent() as Control;
        var local = mouse - Page.List.Position + new Vector2(0, Offset);
        int info = !directional && Page.List.HasPoint(mouse) ?
            Math.Abs(local.Y - Page.RelicTop) < 17 ? 1 : Math.Abs(local.Y - Page.DeckTop) < 17 ? 2 : 0 : 0;
        if (hovered != hot || detail != info)
        {
            hot = hovered;
            detail = info;
            paper.QueueRedraw();
        }
        showQuote = !directional && Page.Stage.HasPoint(mouse) && mouse.X <= (zh ? 222 : 301) &&
            mouse.Y >= Page.Stage.End.Y - 133;
        hash.Add(showQuote);
        hash.Add(index);
        hash.Add(hot);
        hash.Add(older.IsEnabled);
        hash.Add(newer.IsEnabled);
        hash.Add(scroll.Scrollbar.Value);
        hash.Add(scroll.Scrollbar.Visible);
    }

    private void Arrange()
    {
        bindings.Dispose();
        targets.Clear();
        measured = lastOffset = float.NaN;
        align = true;
        var p = Page;
        float scale = layout.Page.Scale;
        scroll.Size = new(layout.Page.Width * scale, p.List.Size.Y * scale);
        if (p.MaxScroll == 0 && content.Position.Y != 0) scroll.InstantlyScrollToTop();
        scroll.Scrollbar.Position = (p.Track.Position - new Vector2(0, p.List.Position.Y)) * scale;
        scroll.Scrollbar.Size = p.Track.Size * scale;
        window.Position = p.List.Position;
        window.Size = p.List.Size;
        paper.Size = new(p.List.Size.X, p.Height);
        portrait.SetBounds(p.Stage);
        result.Size = canvas.Size;
        result.QueueRedraw();
        paper.QueueRedraw();
        canvas.QueueRedraw();
        if (data == null) return;

        var rows = new List<Control[]>();
        var parents = new HashSet<Container>();
        void Row(Control[] buttons, Func<int, Rect2> box, bool fixedRow = false)
        {
            if (buttons.Length == 0) return;
            for (int i = 0; i < buttons.Length; i++)
            {
                var b = buttons[i];
                targets.Add((b, box(i), fixedRow));
                if (b.GetParent() is Container container) parents.Add(container);
            }
            rows.Add(buttons);
        }
        Row(data.Players.Select(v => v.Button).ToArray(), i => p.Player(i, data.Players.Length), true);
        for (int r = 0; r < data.Acts.Length; r++)
        {
            var points = data.Acts[r].Points;
            Row(points.Select(v => v.Button).ToArray(), i => p.Point(r, i, points.Length));
        }
        int offset = 0;
        foreach (var row in data.Relics.Chunk(p.RelicColumns))
        {
            Row(row, i => p.Relic(offset + i));
            offset += row.Length;
        }
        offset = 0;
        foreach (var row in data.Cards.Chunk(p.CardColumns))
        {
            Row(row.Select(v => v.Button).ToArray(), i => p.Card(offset + i));
            offset += row.Length;
        }
        Row(data.Potions, i => p.Inventory(0, i, data.Potions.Length), true);
        Row(data.Badges.Select(v => v.Button).ToArray(), i => p.Inventory(1, i, data.Badges.Length), true);
        foreach (var parent in parents)
        {
            parent.SortChildren += Realign;
            bindings.Remember(parent, () => { parent.SortChildren -= Realign; parent.QueueSort(); });
        }
        for (int r = 0; r < rows.Count; r++)
        {
            var row = rows[r];
            var prev = rows[Math.Max(r - 1, 0)];
            var next = rows[Math.Min(r + 1, rows.Count - 1)];
            for (int i = 0; i < row.Length; i++)
            {
                var b = row[i];
                var links = CollectionLayout.Neighbors(i, row.Length, prev.Length, next.Length);
                Bind(b, row[links.Left], row[links.Right], prev[links.Up], next[links.Down]);
            }
        }
    }

    private void Bind(Control b, Control left, Control right, Control up, Control down)
    {
        bindings.Geometry(b);
        var behavior = b.MouseBehaviorRecursive;
        var oldLeft = b.FocusNeighborLeft;
        var oldRight = b.FocusNeighborRight;
        var oldTop = b.FocusNeighborTop;
        var oldBottom = b.FocusNeighborBottom;
        bindings.Remember(b, () =>
        {
            b.MouseBehaviorRecursive = behavior;
            b.FocusNeighborLeft = oldLeft;
            b.FocusNeighborRight = oldRight;
            b.FocusNeighborTop = oldTop;
            b.FocusNeighborBottom = oldBottom;
        });
        b.PivotOffset = Vector2.Zero;
        b.FocusNeighborLeft = left.GetPath();
        b.FocusNeighborRight = right.GetPath();
        b.FocusNeighborTop = up.GetPath();
        b.FocusNeighborBottom = down.GetPath();
    }

    protected override void AlignContent()
    {
        var page = Page;
        float scale = layout.Page.Scale;
        var origin = new Vector2(0, page.List.Position.Y * scale);
        // Native page transitions tween the entire scroll area from the side.
        if (!scroll.Position.IsEqualApprox(origin)) scroll.Position = origin;
        Place(older, page.Arrow(false), Vector2.Zero);
        Place(newer, page.Arrow(true), Vector2.Zero);
        if (measured != content.Size.Y)
        {
            measured = content.Size.Y;
            scroll.UpdatePadding(0, scroll.Size.Y + (data == null ? 0 : page.MaxScroll * scale) - measured);
            align = true;
        }
        if (data == null || dirty) return;
        portrait.Align(new(page.Stage.Size.X * .55f, Math.Max(0, page.Stage.Size.Y - 610) / 2), .56f);
        float offset = Offset;
        if (offset != lastOffset)
        {
            lastOffset = offset;
            align = true;
            paper.Position = new(0, -offset);
        }
        if (!align) return;
        align = false;
        var transform = canvas.GetGlobalTransform();
        foreach (var (node, box, fixedRow) in targets)
        {
            if (!GodotObject.IsInstanceValid(node) || node.IsQueuedForDeletion()) continue;
            var hit = fixedRow ? box : page.HitBox(box, offset);
            bool visible = hit.HasArea();
            if (!visible) hit = new(box.Position + page.List.Position - new Vector2(0, offset), box.Size);
            node.MouseBehaviorRecursive = visible ? Control.MouseBehaviorRecursiveEnum.Enabled : Control.MouseBehaviorRecursiveEnum.Disabled;
            // Convert through the actual parent, including the native content's current scroll.
            var local = node.GetParent<Control>().GetGlobalTransform().AffineInverse() * transform;
            node.Position = local * hit.Position;
            node.Scale = hit.Size * local.Scale / node.Size.Max(Vector2.One);
        }
    }
}
