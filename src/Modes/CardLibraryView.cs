using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.CardLibrary;
using static SpireSelect.UiTheme;

namespace SpireSelect.Modes;

internal sealed partial class CardLibraryView : SubmenuView
{
    private sealed record Tile(NButton Button, string Text, Texture2D? Icon = null, string Caption = "")
    {
        public Rect2 Box;
        public ButtonState State;
        public bool Selected => Button switch
        {
            NCardPoolFilter pool => pool.IsSelected,
            NCardTypeTickbox type => type.IsTicked,
            NCardCostTickbox cost => cost.IsTicked,
            NTickbox tick => tick.IsTicked,
            _ => false
        };
    }

    private readonly Tile[] pools, filters, sorts, options, tiles;
    private readonly NCardLibraryGrid grid;
    private readonly Control content;
    private readonly NScrollbar scrollbar;
    private readonly RichTextLabel empty;
    private readonly NSearchBar search;
    private readonly NClearSearchButton clear;
    private readonly List<SortingOrders> priority;
    private CardLibraryLayout Library => new(layout);
    protected override int Count => pools.Count(p => p.Button.Visible);
    protected override Rect2 BackBox => Library.Back;
    private int results;
    private bool clearHot;

    public CardLibraryView(NCardLibrary screen, bool zh) : base(screen, zh)
    {
        grid = screen.GetNode<NCardLibraryGrid>("%CardGrid");
        content = grid.GetNode<Control>("ScrollContainer");
        scrollbar = grid.GetNode<NScrollbar>("Scrollbar");
        empty = screen.GetNode<RichTextLabel>("%NoResultsLabel");
        search = screen.GetNode<NSearchBar>("%SearchBar");
        clear = search.GetNode<NClearSearchButton>("ClearButton");
        priority = AccessTools.Field(typeof(NCardLibrary), "_sortingPriority")?.GetValue(screen) as List<SortingOrders>
            ?? throw new InvalidOperationException("Missing card sort order");

        Texture2D Image(Control b) => b.GetNode<TextureRect>("Image").Texture
            ?? throw new InvalidOperationException($"Missing {b.Name} image");
        Tile Pool(string id, string cn, string en)
        {
            var b = screen.GetNode<NCardPoolFilter>($"%{id}Pool");
            return new(b, zh ? cn : en, Image(b), en);
        }
        Tile Type(string id, string cn)
        {
            var b = screen.GetNode<NCardTypeTickbox>($"%{id}Type");
            return new(b, zh ? cn : id, Image(b));
        }
        Tile Labelled<T>(string id, string path = "Label") where T : NButton
        {
            var b = screen.GetNode<T>("%" + id);
            return new(b, b.GetNode<Label>(path).Text);
        }
        pools = [Pool("Ironclad", "铁甲战士", "IRONCLAD"), Pool("Silent", "静默猎手", "SILENT"),
            Pool("Regent", "储君", "REGENT"), Pool("Necrobinder", "亡灵契约师", "NECROBINDER"),
            Pool("Defect", "故障机器人", "DEFECT"), Pool("Fool", "愚者", "FOOL"),
            Pool("Colorless", "无色", "COLORLESS"), Pool("Ancients", "先古之民", "ANCIENTS"), Pool("Misc", "其他", "OTHER")];
        filters = [Type("Attack", "攻击"), Type("Skill", "技能"), Type("Power", "能力"), Type("Other", "其他"),
            .. new[] { "Common", "Uncommon", "Rare", "Other" }.Select(id => Labelled<NCardRarityTickbox>(id + "Rarity")),
            .. new[] { "0", "1", "2", "3+", "X" }.Select(id => new Tile(screen.GetNode<NCardCostTickbox>("%Cost" + id), id))];
        sorts = [.. new[] { "Rarity", "CardType", "Cost", "Alphabet" }
            .Select(id => Labelled<NCardViewSortButton>(id + "Sorter", "HBoxContainer/Label"))];
        options = [.. new[] { "MultiplayerCards", "Stats", "Upgrades" }.Select(id => Labelled<NLibraryStatTickbox>(id))];
        tiles = [.. pools, .. filters, .. sorts, .. options];
    }

    protected override void Mount()
    {
        restore.Fade(screen.GetNode<Control>("Sidebar/Panel"));
        var count = screen.GetNode<Control>("%CardCountLabel");
        restore.Fade(count);
        IgnoreSpacers(count);
        restore.Fade(empty);
        restore.Fade(grid.GetNode<Control>("BorderGradient"));
        restore.Fade(scrollbar);
        restore.Fade(clear.GetNode<Control>("Image"));
        IgnoreSpacers(screen.GetNode<Control>("Sidebar"));
        foreach (var tile in tiles)
        {
            var b = tile.Button;
            restore.Geometry(b);
            // Rarity buttons reset their own modulation on enable. Hide just their artwork.
            foreach (var part in b.GetChildren().OfType<CanvasItem>()) restore.Fade(part);
            var min = b.CustomMinimumSize;
            var clip = b.ClipContents;
            restore.Remember(b, () => { b.CustomMinimumSize = min; b.ClipContents = clip; });
            b.CustomMinimumSize = Vector2.Zero;
            b.ClipContents = true;
            ResetNeighbors(b);
        }
        ResetNeighbors(search.TextArea);
        restore.Geometry(search);
        StyleSearch();
        restore.Geometry(content);
        restore.Geometry(scrollbar);
        restore.Geometry(grid);
        var offset = grid.YOffset;
        var clipped = grid.ClipContents;
        restore.Remember(grid, () => { grid.ClipContents = clipped; grid.YOffset = offset; });
        grid.ClipContents = true;
        grid.YOffset = CardLibraryLayout.GridOffset;
    }

    // Leave the original controls under their containers so signal connections and paths survive.
    private void IgnoreSpacers(Control node)
    {
        if (node is NButton or NSearchBar) return;
        var filter = node.MouseFilter;
        restore.Remember(node, () => node.MouseFilter = filter);
        node.MouseFilter = Control.MouseFilterEnum.Ignore;
        foreach (var child in node.GetChildren().OfType<Control>()) IgnoreSpacers(child);
    }

    private void ResetNeighbors(Control node)
    {
        // Old vertical links jump across the whole page after moving the sort and option rows.
        var left = node.FocusNeighborLeft;
        var up = node.FocusNeighborTop;
        var right = node.FocusNeighborRight;
        var down = node.FocusNeighborBottom;
        restore.Remember(node, () =>
        {
            node.FocusNeighborLeft = left;
            node.FocusNeighborTop = up;
            node.FocusNeighborRight = right;
            node.FocusNeighborBottom = down;
        });
        node.FocusNeighborLeft = node.FocusNeighborRight = node.FocusNeighborTop = node.FocusNeighborBottom = "";
    }

    private void StyleSearch()
    {
        var field = search.TextArea;
        foreach (string key in new[] { "normal", "focus" })
        {
            var old = field.HasThemeStyleboxOverride(key) ? field.GetThemeStylebox(key) : null;
            restore.Remember(field, () =>
            {
                if (old != null) field.AddThemeStyleboxOverride(key, old);
                else field.RemoveThemeStyleboxOverride(key);
            });
            field.AddThemeStyleboxOverride(key, new StyleBoxEmpty { ContentMarginLeft = 54, ContentMarginRight = 48 });
        }
        foreach (string key in new[] { "font_color", "font_placeholder_color", "caret_color", "font_selected_color", "selection_color" })
        {
            Color? old = field.HasThemeColorOverride(key) ? field.GetThemeColor(key) : null;
            restore.Remember(field, () =>
            {
                if (old.HasValue) field.AddThemeColorOverride(key, old.Value);
                else field.RemoveThemeColorOverride(key);
            });
            field.AddThemeColorOverride(key, key switch { "selection_color" => Yellow, "font_placeholder_color" => Muted, _ => Ink });
        }
    }

    protected override void Refresh(Vector2 mouse, bool resized, ref HashCode hash)
    {
        if (resized)
        {
            int index = 0;
            foreach (var p in pools)
            {
                if (!p.Button.Visible) continue;
                p.Box = Library.Pool(index++);
                if (index <= (layout.Count > 8 ? 5 : 4))
                    p.Button.FocusNeighborTop = index <= 4 ? sorts[index - 1].Button.GetPath() : search.TextArea.GetPath();
                else p.Button.FocusNeighborTop = "";
            }
            for (int i = 0; i < filters.Length; i++) filters[i].Box = Library.Filter(i);
            for (int i = 0; i < sorts.Length; i++) sorts[i].Box = Library.Sort(i);
            for (int i = 0; i < options.Length; i++) options[i].Box = Library.Option(i);
            sorts[^1].Button.FocusNeighborRight = search.TextArea.GetPath();
            search.TextArea.FocusNeighborLeft = sorts[^1].Button.GetPath();
            search.TextArea.FocusNeighborRight = clear.GetPath();
            var area = Library.Grid;
            grid.Scale = Vector2.One * layout.Page.Scale;
            grid.Position = area.Position * layout.Page.Scale;
            grid.Size = area.Size;
            // Keep the game's vertical drag, row recycling and deferred height updates intact.
            content.Position = new(56, content.Position.Y);
            content.Size = new(Library.ContentWidth, content.Size.Y);
            scrollbar.Position = Library.Track.Position - area.Position;
            scrollbar.Size = Library.Track.Size;
        }
        float dt = (float)screen.GetProcessDeltaTime();
        bool motion = ButtonPatch.Motion;
        foreach (var t in tiles)
        {
            var b = t.Button;
            if (!b.Visible) continue;
            bool hot = ModeLayout.Highlighted(t.Box, mouse, directional, b.HasFocus(), b.IsEnabled);
            t.State = t.State.Step(b.IsEnabled, hot, hot && ButtonPatch.Pressed(b), dt, motion);
            hash.Add(t.State);
            hash.Add(t.Selected);
            hash.Add(b.IsEnabled);
        }
        results = grid.VisibleCards.Count();
        clearHot = directional ? clear.HasFocus() : new Rect2(Library.Search.End - new Vector2(48, 50), new(48, 48)).HasPoint(mouse);
        hash.Add(clearHot);
        hash.Add(search.TextArea.HasFocus());
        hash.Add(search.Text.Length != 0);
        hash.Add(results);
        hash.Add(empty.Visible);
        hash.Add(content.Size.Y);
        hash.Add(scrollbar.Visible);
        hash.Add(scrollbar.Value);
        foreach (var key in priority) hash.Add(key);
    }

    protected override void AlignContent()
    {
        var origin = screen.GlobalPosition;
        foreach (var t in tiles)
            if (t.Button.Visible) Place(t.Button, t.Box, t.Button.GetParent<Control>().GlobalPosition - origin);
        var box = Library.Search;
        search.Size = box.Size;
        search.Scale = Vector2.One * layout.Page.Scale;
        search.Position = origin + box.Position * layout.Page.Scale - search.GetParent<Control>().GlobalPosition;
    }
}
