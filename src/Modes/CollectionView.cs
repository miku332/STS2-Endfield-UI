using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;

namespace SpireSelect.Modes;

internal abstract partial class CollectionView<T> : SubmenuView where T : Control
{
    protected sealed record Item(T Button, Control Holder, int Category)
    {
        public Rect2 Box;
    }

    protected sealed record Group(Item[] Items, string Name, Texture2D? Icon)
    {
        public float Top;
        public Rect2 Divider;
    }

    protected sealed record Section(string Caption, string Title, string Note, Group[] Groups)
    {
        public Button Tab = null!;
        public int Count { get; } = Groups.Sum(g => g.Items.Length);
        public float Top;
        public ButtonState State;
    }

    private readonly NScrollableContainer scroll;
    protected readonly Control content;
    private Control listArt = null!;
    protected Section[] sections = [];
    protected readonly List<Item> items = new();
    protected readonly List<GridContainer> grids = new();
    private readonly System.Reflection.FieldInfo target = AccessTools.Field(typeof(NScrollableContainer), "_targetDragPosY")
        ?? throw new MissingFieldException("Collection scroll target");
    protected CollectionLayout Page => new(layout);
    private float height, measuredHeight;
    private bool pendingLayout;
    private readonly Dictionary<T, Item> entries = new();
    private Item? selected;
    private int jumpedCategory = -1;
    private float jumpOffset;
    private Section? jump;
    private int active;
    protected override int Count => items.Count;
    protected override Rect2 BackBox => Page.Back;

    protected sealed record Labels(string Title, string English, string Kind, string EnglishKind, string Table, string Placeholder);
    private readonly Labels labels;

    protected CollectionView(NSubmenu screen, bool zh, Labels labels) : base(screen, zh)
    {
        this.labels = labels;
        scroll = screen.GetNode<NScrollableContainer>("%ScreenContents");
        content = scroll.GetNode<MarginContainer>("Content");
        if (target.FieldType != typeof(float)) throw new InvalidOperationException("Unexpected scroll target");
    }

    protected virtual float Inset => 42;
    protected virtual bool HoverOnly => false;
    protected virtual float JumpTo(Section section, float total) => Page.Jump(section.Top, total, Inset);
    protected virtual int VerticalNeighbor(Item current, Item[] row, int fallback) => fallback;
    protected abstract void HideHeaders();
    protected abstract void ReadDetail(Item item);
    protected abstract float ArrangeSection(Section section, float y, List<Item[]> rows);
    protected abstract void AlignIcon(Item item, float scale);

    protected override void Mount()
    {
        restore.Geometry(content);
        // Content has a native minimum width of 1920. Pin its origin to the list when it overflows.
        var horizontal = content.GrowHorizontal;
        var vertical = content.GrowVertical;
        restore.Remember(content, () => { content.GrowHorizontal = horizontal; content.GrowVertical = vertical; });
        content.GrowHorizontal = content.GrowVertical = Control.GrowDirection.End;
        restore.Geometry(scroll.Scrollbar);
        restore.Geometry(scroll);
        bool clip = scroll.ClipContents;
        restore.Remember(scroll, () => { scroll.ClipContents = clip; scroll.UpdatePadding(); });
        scroll.ClipContents = true;
        restore.Fade(scroll.GetNode<Control>("BorderGradient"));
        restore.Fade(scroll.Scrollbar);
        HideHeaders();
        foreach (var section in sections)
        {
            section.Tab = new Button { FocusMode = Control.FocusModeEnum.None,
                MouseDefaultCursorShape = Control.CursorShape.PointingHand, Modulate = Colors.Transparent };
            canvas.AddChild(section.Tab);
            section.Tab.Disabled = section.Count == 0;
            section.Tab.Pressed += () => jump = section;
        }
        foreach (var grid in grids)
        {
            grid.SortChildren += Invalidate;
            grid.ItemRectChanged += Invalidate;
            restore.Remember(grid, () =>
            {
                grid.SortChildren -= Invalidate;
                grid.ItemRectChanged -= Invalidate;
                grid.QueueSort();
            });
        }
        foreach (var item in items) Bind(item);
        // Keep the drawing surface inside the viewport, behind the original clickable icons.
        listArt = new Control { Name = "CollectionListArt", MouseFilter = Control.MouseFilterEnum.Ignore };
        scroll.AddChild(listArt);
        restore.Remember(listArt, () =>
        {
            listArt.Draw -= PaintList;
            listArt.Visible = false;
            listArt.QueueFree();
        });
        scroll.MoveChild(listArt, content.GetIndex());
        listArt.Draw += PaintList;
        // Native scrolling runs after ProcessFrame, including the last frame of the bounce.
        content.ItemRectChanged += listArt.QueueRedraw;
        restore.Remember(content, () => content.ItemRectChanged -= listArt.QueueRedraw);
        MountDetail();
    }

    protected void Ignore(Control node)
    {
        var mode = node.MouseFilter;
        restore.Remember(node, () => node.MouseFilter = mode);
        node.MouseFilter = Control.MouseFilterEnum.Ignore;
    }

    private void Bind(Item item)
    {
        var b = item.Button;
        restore.Geometry(b);
        var min = b.CustomMinimumSize;
        var scale = item.Holder.Scale;
        var left = b.FocusNeighborLeft;
        var right = b.FocusNeighborRight;
        var up = b.FocusNeighborTop;
        var down = b.FocusNeighborBottom;
        entries.Add(b, item);
        b.SetMeta("spire_collection_detail", true);
        restore.Remember(b, () =>
        {
            b.RemoveMeta("spire_collection_detail");
            b.CustomMinimumSize = min;
            b.FocusNeighborLeft = left;
            b.FocusNeighborRight = right;
            b.FocusNeighborTop = up;
            b.FocusNeighborBottom = down;
            item.Holder.Scale = scale;
        });
        b.CustomMinimumSize = Vector2.Zero;
    }

    private void Invalidate() => pendingLayout = true;

    private void Arrange()
    {
        var page = Page;
        float scale = layout.Page.Scale;
        scroll.Position = page.List.Position * scale;
        scroll.Size = page.List.Size * scale;
        listArt.Size = page.List.Size;
        listArt.Scale = Vector2.One * scale;
        content.Position = new(0, content.Position.Y);
        scroll.Scrollbar.Position = page.Track.Position * scale;
        scroll.Scrollbar.Size = page.Track.Size * scale;
        float y = Inset;
        var rows = new List<Item[]>();
        for (int i = 0; i < sections.Length; i++)
        {
            var s = sections[i];
            var tab = page.Tab(i, sections.Length);
            s.Tab.Position = tab.Position;
            s.Tab.Size = tab.Size;
            s.Top = y;
            if (s.Count == 0) continue;
            y = ArrangeSection(s, y, rows);
        }
        height = y;
        for (int r = 0; r < rows.Count; r++)
        {
            var row = rows[r];
            var prev = rows[Math.Max(0, r - 1)];
            var next = rows[Math.Min(rows.Count - 1, r + 1)];
            for (int j = 0; j < row.Length; j++)
            {
                var links = CollectionLayout.Neighbors(j, row.Length, prev.Length, next.Length);
                var b = row[j].Button;
                b.FocusNeighborLeft = row[links.Left].Button.GetPath();
                b.FocusNeighborRight = row[links.Right].Button.GetPath();
                b.FocusNeighborTop = prev[VerticalNeighbor(row[j], prev, links.Up)].Button.GetPath();
                b.FocusNeighborBottom = next[VerticalNeighbor(row[j], next, links.Down)].Button.GetPath();
            }
        }
        measuredHeight = -1;
        pendingLayout = true;
        listArt.QueueRedraw();
    }

    protected override void AlignContent()
    {
        if (content.Position.X != 0) content.Position = new(0, content.Position.Y);
        if (measuredHeight != content.Size.Y)
        {
            measuredHeight = content.Size.Y;
            // The native margin container still measures its ten-column rows. Adjust only
            // the scroll limit, keeping wheel, drag and controller focus in screen units.
            scroll.UpdatePadding(0, Math.Max(scroll.Size.Y, height * layout.Page.Scale) - measuredHeight);
            pendingLayout = true;
        }
        if (!pendingLayout) return;
        pendingLayout = false;
        var origin = content.GlobalPosition;
        foreach (var item in items)
        {
            Place(item.Button, item.Box, item.Button.GetParent<Control>().GlobalPosition - origin);
            AlignIcon(item, layout.Page.Scale);
        }
    }

    // Read the current input owner, never the previous hover or the game's remembered focus in mouse mode.
    private Item? CurrentItem(Vector2 mouse)
    {
        var viewport = screen.GetViewport();
        Node? node = directional ? viewport.GuiGetFocusOwner() : viewport.GuiGetHoveredControl();
        while (node != null && node != screen)
        {
            if (node is T button && entries.TryGetValue(button, out var item))
                return directional || Page.HitsTile(mouse, content.Position.Y, item.Box) ? item : null;
            node = node.GetParent();
        }
        return null;
    }

    protected override void Refresh(Vector2 mouse, bool resized, ref HashCode hash)
    {
        if (resized) Arrange();
        var page = Page;
        var scale = layout.Page.Scale;
        if (jump != null)
        {
            float y = JumpTo(jump, height);
            target.SetValue(scroll, -y * scale);
            content.Position = new(content.Position.X, -y * scale);
            scroll.Scrollbar.SetValueWithoutAnimation(100 * y / Math.Max(1, page.MaxScroll(height)));
            jumpedCategory = Array.IndexOf(sections, jump);
            jumpOffset = y;
            jump = null;
        }
        var current = CurrentItem(mouse);
        if (!ReferenceEquals(current, selected))
        {
            selected = current;
            body.Visible = current != null;
            if (current != null)
            {
                ReadDetail(current);
                FitDescription();
            }
            else body.Text = "";
            listArt.QueueRedraw();
            canvas.QueueRedraw();
        }
        else if (resized && current != null) FitDescription();
        float offset = -content.Position.Y / scale;
        active = Array.FindIndex(sections, s => s.Count > 0);
        for (int i = 0; i < sections.Length; i++)
        {
            var s = sections[i];
            if (s.Count != 0 && offset >= s.Top - Inset - 1) active = i;
            s.State = s.State.Step(!s.Tab.Disabled, !directional && page.Tab(i, sections.Length).HasPoint(mouse), s.Tab.ButtonPressed,
                (float)screen.GetProcessDeltaTime(), ButtonPatch.Motion);
            hash.Add(s.State);
        }
        // Several short categories can share the last scroll position.
        if (offset >= page.MaxScroll(height) - 1)
        {
            int last = Array.FindLastIndex(sections, s => s.Count > 0);
            active = selected != null && selected.Category >= active && sections[selected.Category].Top >= offset + Inset - 1
                ? selected.Category : last;
        }
        // Jumping can highlight a tab without selecting any of its entries.
        if (Math.Abs(offset - jumpOffset) > 1) jumpedCategory = -1;
        if (jumpedCategory >= 0) active = jumpedCategory;
        if (HoverOnly && selected != null && page.ListWindow(content.Position.Y).Intersects(selected.Box))
            active = selected.Category;
        hash.Add(active);
        hash.Add(selected);
        hash.Add(directional);
        hash.Add(scroll.Scrollbar.Value);
    }
}
