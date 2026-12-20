using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.Bestiary;
using MegaCrit.Sts2.Core.Rooms;

namespace SpireSelect.Modes;

internal sealed partial class BestiaryView : SubmenuView
{
    private sealed record Chapter(string Name, string English, float Top, Button Tab);
    private sealed record Row(NBestiaryEntry Button, Chapter Chapter, string Name, Rect2 Box, bool Heading);
    private readonly NBestiary book;
    private readonly NScrollableContainer scroll;
    private readonly Control content, stage, moves, stats, moveList;
    private readonly VBoxContainer list;
    private readonly NBestiaryModeButton mode;
    private readonly NBestiaryCharacterFilter[] filters;
    private readonly RichTextLabel dialogue;
    private readonly List<Row> rows = [];
    private readonly List<Chapter> chapters = [];
    private readonly System.Reflection.FieldInfo selection = AccessTools.Field(typeof(NBestiary), "_selectedEntry")
        ?? throw new MissingFieldException("Bestiary selection");
    private readonly System.Reflection.FieldInfo target = AccessTools.Field(typeof(NScrollableContainer), "_targetDragPosY")
        ?? throw new MissingFieldException("Bestiary scrolling");
    private Control art = null!;
    private Row current = null!;
    private NBestiaryMoveButton[] actions = [];
    private string[] subtitles = [];
    private string caption = "";
    private float height, measured = -1;
    private bool dirty = true, actionsChanged = true;
    private Chapter? jump, active;
    private float jumpOffset = float.NaN;
    private Node? focused;
    private Vector2 pointer;
    private BestiaryLayout Page => new(layout);
    protected override int Count => rows.Count;
    protected override Rect2 BackBox => new CollectionLayout(layout).Back;

    public BestiaryView(NBestiary book, bool zh) : base(book, zh)
    {
        this.book = book;
        scroll = book.GetNode<NScrollableContainer>("%Sidebar");
        content = scroll.GetNode<Control>("Content");
        list = book.GetNode<VBoxContainer>("%BestiaryList");
        stage = book.GetNode<Control>("%LayoutContainer");
        moves = book.GetNode<Control>("%MoveContainer");
        moveList = book.GetNode<Control>("%MoveList");
        stats = book.GetNode<Control>("%StatsContainer");
        mode = book.GetNode<NBestiaryModeButton>("%ModeButton");
        var pool = book.GetNode<Control>("%PoolFilters");
        filters = LiveChildren(pool).Cast<NBestiaryCharacterFilter>().ToArray();
        dialogue = book.GetNode<RichTextLabel>("%DialogueText");
        if (filters.Length is < 1 or > 14)
            throw new InvalidOperationException($"Bestiary filters: {filters.Length} active, {pool.GetChildCount()} total");
        if (target.FieldType != typeof(float) || selection.FieldType != typeof(NBestiaryEntry))
            throw new InvalidOperationException("Unsupported bestiary layout");
    }

    // FreeChildren queues old nodes until the end of the frame. A reused screen can
    // already contain the next set of filters, entries or moves in that same frame.
    private static IEnumerable<Node> LiveChildren(Node parent) =>
        parent.GetChildren().Where(child => !child.IsQueuedForDeletion());

    protected override void Mount()
    {
        foreach (var node in new Control[] { stage, scroll, content, scroll.Scrollbar, mode, moves, stats }) restore.Geometry(node);
        foreach (var node in new Control[] { mode, scroll.Scrollbar, moves.GetNode<Control>("VBoxContainer"),
            stats.GetNode<Control>("VBoxContainer"), book.GetNode<Control>("%MonsterName") }) restore.Fade(node);
        foreach (string path in new[] { "%UnderConstruction", "%SelectionArrow", "%DialogueLine" })
        {
            var node = book.GetNode<Control>(path);
            bool visible = node.Visible;
            restore.Remember(node, () => node.Visible = visible);
            node.Visible = false;
        }
        var min = scroll.CustomMinimumSize;
        bool clip = scroll.ClipContents, stageClip = stage.ClipContents;
        var grow = content.GrowVertical;
        restore.Remember(scroll, () =>
        {
            scroll.CustomMinimumSize = min;
            scroll.ClipContents = clip;
            content.GrowVertical = grow;
            scroll.UpdatePadding();
        });
        restore.Remember(stage, () => stage.ClipContents = stageClip);
        scroll.ClipContents = stage.ClipContents = true;
        scroll.CustomMinimumSize = Vector2.Zero;
        content.GrowVertical = Control.GrowDirection.End;
        art = new Control { Name = "BestiaryRows", MouseFilter = Control.MouseFilterEnum.Ignore };
        scroll.AddChild(art);
        scroll.MoveChild(art, content.GetIndex());
        art.Draw += PaintList;
        content.ItemRectChanged += art.QueueRedraw;
        list.SortChildren += Invalidate;
        restore.Remember(art, () =>
        {
            list.SortChildren -= Invalidate;
            content.ItemRectChanged -= art.QueueRedraw;
            art.Draw -= PaintList;
            art.Visible = false;
            art.QueueFree();
            list.QueueSort();
        });
        IgnorePanel(moves);
        IgnorePanel(stats);
        foreach (var filter in filters) restore.Geometry(filter);
        moveList.ChildOrderChanged += InvalidateActions;
        restore.Remember(moveList, () =>
        {
            moveList.ChildOrderChanged -= InvalidateActions;
            ((Container)moveList).QueueSort();
        });
        restore.Remember(filters[0].GetParent<Container>(), () => filters[0].GetParent<Container>().QueueSort());
        ReadRows();
    }

    // Only native action and character buttons should catch clicks in these panels.
    private void IgnorePanel(Control panel)
    {
        if (panel is NBestiaryMoveButton or NBestiaryCharacterFilter) return;
        var mouse = panel.MouseFilter;
        restore.Remember(panel, () => panel.MouseFilter = mouse);
        panel.MouseFilter = Control.MouseFilterEnum.Ignore;
        foreach (var child in panel.GetChildren().OfType<Control>()) IgnorePanel(child);
    }

    private void Invalidate() => dirty = true;
    private void InvalidateActions() => actionsChanged = true;

    private void ReadRows()
    {
        float y = 37;
        RoomType? last = null;
        foreach (var child in LiveChildren(list))
        {
            if (child is NBestiaryLabelDivider divider)
            {
                restore.Fade(divider);
                var mouse = divider.MouseFilter;
                restore.Remember(divider, () => divider.MouseFilter = mouse);
                divider.MouseFilter = Control.MouseFilterEnum.Ignore;
                string name = divider.GetNode<RichTextLabel>("Label").GetParsedText();
                string english = name switch { "密林" => "OVERGROWTH", "暗港" => "UNDERDOCKS", "巢穴" => "HIVE",
                    "荣耀" => "GLORY", "事件" => "EVENTS", _ => name.ToUpperInvariant() };
                var tab = new Button { FocusMode = Control.FocusModeEnum.None, Modulate = Colors.Transparent,
                    MouseDefaultCursorShape = Control.CursorShape.PointingHand };
                canvas.AddChild(tab);
                var chapter = new Chapter(name, english, y, tab);
                chapters.Add(chapter);
                tab.Pressed += () => jump = chapter;
                last = null;
                continue;
            }
            if (child is not NBestiaryEntry entry || chapters.Count == 0) throw new InvalidOperationException("Unexpected bestiary row");
            bool heading = last != entry.Entry.roomType;
            if (heading) y += rows.Count == 0 ? 52 : 76;
            last = entry.Entry.roomType;
            restore.Fade(entry);
            restore.Geometry(entry);
            var title = entry.IsDiscovered ? entry.Entry.GetEntryTitle() : zh ? "未知" : "Unknown";
            rows.Add(new(entry, chapters[^1], title, new(55, y, 313, 84), heading));
            y += 93;
        }
        foreach (var chapter in chapters) chapter.Tab.Disabled = !rows.Any(row => row.Chapter == chapter);
        height = y + 33;
        if (rows.Count == 0) throw new InvalidOperationException("Empty bestiary");
    }

    private static string English(string table, string key)
    {
        var local = LocManager.Instance.GetTable(table);
        var fallback = AccessTools.Field(typeof(LocTable), "_fallback")?.GetValue(local) as LocTable;
        return fallback?.HasEntry(key) == true ? fallback.GetRawText(key).ToUpperInvariant() : "";
    }

    private void ReadSelection(NBestiaryEntry selected)
    {
        current = rows.First(r => r.Button == selected && selected.IsDiscovered);
        var monster = selected.Entry.monsterModel;
        caption = !zh ? "" : monster != null ? English("monsters", monster.Title.LocEntryKey)
            : English("encounters", selected.Entry.encounterModel.Title.LocEntryKey);
        actions = LiveChildren(moveList).Cast<NBestiaryMoveButton>().ToArray();
        actionsChanged = false;
        subtitles = actions.Select(b =>
        {
            if (!zh) return "";
            var move = b.Move;
            if (move.animId != null) return English("bestiary", "ACTION_NAME." + move.animId);
            if (move.stateId == null || monster == null)
            {
                const string stun = "GENERIC.moves.STUNNED.title";
                return LocManager.Instance.GetTable("monsters").GetRawText(stun) == move.displayName ? English("monsters", stun) : "";
            }
            string id = move.stateId.EndsWith("_MOVE") ? move.stateId[..^5] : move.stateId;
            return English("monsters", $"{monster.Id.Entry}.moves.{id}.title");
        }).ToArray();
        art.QueueRedraw();
    }

    protected override void Refresh(Vector2 mouse, bool resized, ref HashCode hash)
    {
        if (selection.GetValue(book) is not NBestiaryEntry selected) throw new InvalidOperationException("No monster selected");
        if (selected != current?.Button || actionsChanged) ReadSelection(selected);
        var previous = pointer;
        pointer = mouse;
        float scale = layout.Page.Scale;
        if (resized)
        {
            Place(scroll, Page.Sidebar, Vector2.Zero);
            Place(scroll.Scrollbar, Page.Track, Vector2.Zero);
            art.Scale = Vector2.One * scale;
            art.Size = Page.Sidebar.Size;
            for (int i = 0; i < chapters.Count; i++)
            {
                var box = new CollectionLayout(layout).Tab(i, chapters.Count);
                chapters[i].Tab.Position = box.Position;
                chapters[i].Tab.Size = box.Size;
            }
            measured = -1;
            dirty = true;
            art.QueueRedraw();
        }
        if (jump != null)
        {
            jumpOffset = Page.Jump(jump.Top, height);
            target.SetValue(scroll, -jumpOffset * scale);
            content.Position = new(0, -jumpOffset * scale);
            scroll.Scrollbar.SetValueWithoutAnimation(100 * jumpOffset / Math.Max(1, height - Page.Sidebar.Size.Y));
            active = jump;
            jump = null;
        }
        float offset = -content.Position.Y / scale;
        if (float.IsNaN(jumpOffset) || Math.Abs(offset - jumpOffset) > 1)
        {
            jumpOffset = float.NaN;
            active = offset > 0 && offset + Page.Sidebar.Size.Y >= height - 1
                ? chapters.Last(c => !c.Tab.Disabled)
                : chapters.LastOrDefault(c => c.Top <= offset + 44 && !c.Tab.Disabled) ?? chapters[0];
        }
        UpdatePortraits(offset);
        hash.Add(active);
        hash.Add(current);
        hash.Add(actions);
        hash.Add(stats.Visible);
        hash.Add(scroll.Scrollbar.Value);
        hash.Add(directional);
        var focus = directional ? screen.GetViewport().GuiGetFocusOwner() : null;
        hash.Add(focus);
        foreach (var chapter in chapters) hash.Add(chapter.Tab.GetRect().HasPoint(mouse));
        hash.Add(Page.Mode(!stats.Visible).HasPoint(mouse));
        if (stats.Visible)
            for (int i = 0; i < filters.Length; i++) hash.Add(Page.Filter(i, filters.Length).HasPoint(mouse));
        else
            for (int i = 0; i < actions.Length; i++) hash.Add(Page.Move(i, actions.Length).HasPoint(mouse));
        if (stats.Visible) foreach (var filter in filters) hash.Add(filter.IsSelected);
        if (mouse != previous || focused != focus) art.QueueRedraw();
        focused = focus;
    }
}
