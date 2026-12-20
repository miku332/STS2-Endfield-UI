using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Nodes.Screens.CardLibrary;
using static SpireSelect.UiTheme;

namespace SpireSelect.Cards;

[HarmonyPatch(typeof(NCardGrid), nameof(NCardGrid.SetCards))]
internal static class DeckPatch
{
    internal static readonly ConditionalWeakTable<NCardGrid, DeckView> Views = new();

    // Set the number of columns before the game creates its holders and focus neighbors.
    [HarmonyPrefix]
    private static void Before(NCardGrid __instance, IReadOnlyList<CardModel> __0, PileType __1)
    {
        var grid = __instance;
        if (grid.GetType() != typeof(NCardGrid) || grid.GetParent() is not Control parent ||
            !Supports(parent.GetType(), __1) || LocManager.Instance?.Language is not ("zhs" or "eng")) return;
        DeckView? view = null;
        try
        {
            if (!Views.TryGetValue(grid, out view))
            {
                view = new DeckView(parent, grid, __1, LocManager.Instance.Language == "zhs");
                Views.Add(grid, view);
                view.Mount(__0.Count);
            }
            else view.Refresh(__0.Count);
        }
        catch (Exception error)
        {
            if (view != null) view.Fail(error);
            else GD.PushWarning($"[Endfield-UI] Original {__1} retained: {error.GetType().Name}");
        }
    }

    public static bool Supports(Type screen, PileType pile) => screen == typeof(NDeckViewScreen) && pile == PileType.Deck ||
        screen == typeof(NCardPileScreen) && pile is PileType.Draw or PileType.Discard or PileType.Exhaust;
}

internal sealed class DeckView(Control screen, NCardGrid grid, PileType pile, bool zh) : DeckOverlay(screen, zh)
{
    private readonly Control content = grid.GetNode<Control>("ScrollContainer");
    private readonly NScrollbar scroll = grid.GetNode<NScrollbar>("Scrollbar");
    private readonly string note = screen.GetNode<RichTextLabel>("%BottomLabel").GetParsedText().Split('\n')[0];
    private readonly (string Cn, string En, string Image) title = pile switch
    {
        PileType.Draw => ("抽牌堆", "DRAW PILE", "packed/combat_ui/draw_pile.png"),
        PileType.Discard => ("弃牌堆", "DISCARD PILE", "packed/combat_ui/discard_pile.png"),
        PileType.Exhaust => ("消耗牌堆", "EXHAUST PILE", "packed/combat_ui/exhaust_pile.png"),
        _ => ("牌组", "DECK", "atlases/ui_atlas.sprites/top_bar/top_bar_deck.tres")
    };
    private Texture2D? icon;
    private HBoxContainer? removalCost;
    private NCardViewSortButton[] sorts = [];
    private List<SortingOrders> priority = [];
    private string[] labels = [];
    private int total;
    protected override int Count => total;

    public void Mount(int count)
    {
        total = count;
        var path = $"res://images/{title.Image}";
        if (ResourceLoader.Exists(path)) icon = ResourceLoader.Load<Texture2D>(path);
        if (root.GetParent().GetNodeOrNull<ColorRect>("CapstoneBackstop") is { } shade) Frost(shade, .43f);
        if (pile == PileType.Deck) MountSorts();
        else
        {
            // The pile has a second black tween on top of the shared backdrop.
            var bg = root.GetNode<ColorRect>("Background");
            var color = bg.Color;
            undo.Remember(bg, () => bg.Color = color);
            bg.Color = Colors.Transparent;
        }
        undo.Fade(root.GetNode<Control>("BottomText"));
        PrepareGrid(grid, content, scroll);
        Attach();
        // Minty Spire 2 adds the removal cost after the deck's _Ready, after SetCards.
        Callable.From(() =>
        {
            if (disposed || !GodotObject.IsInstanceValid(root)) return;
            try { BindRemovalCost(); }
            catch (Exception error) { GD.PushWarning($"[Endfield-UI] Original removal cost retained: {error.GetType().Name}"); }
        }).CallDeferred();
        if (!disposed) GD.Print($"[Endfield-UI] {pile} browser bound: {count} cards");
    }

    private void BindRemovalCost()
    {
        const string gold = "res://images/atlases/ui_atlas.sprites/top_bar/top_bar_gold.tres";
        foreach (var row in root.GetChildren().OfType<HBoxContainer>())
        {
            if (row.GetChildCount() != 3 || row.GetChild(0) is not Label || row.GetChild(2) is not Label ||
                row.GetChild(1) is not TextureRect { Texture: { } image } || image.ResourcePath != gold) continue;
            undo.Geometry(row);
            int z = row.ZIndex;
            undo.Remember(row, () => row.ZIndex = z);
            row.ZIndex = canvas.ZIndex + 1;
            row.PivotOffset = Vector2.Zero;
            removalCost = row;
            Update();
            GD.Print($"[Endfield-UI] {pile} removal cost aligned");
            break;
        }
    }

    private void MountSorts()
    {
        priority = AccessTools.Field(typeof(NDeckViewScreen), "_sortingPriority")?.GetValue(root) as List<SortingOrders>
            ?? throw new InvalidOperationException("Missing deck sorting priority");
        sorts = [.. new[] { "Obtained", "CardType", "Cost", "Alphabetical" }
            .Select(id => root.GetNode<NCardViewSortButton>($"%{id}Sorter"))];
        labels = sorts.Select(b => b.GetNode<Label>("HBoxContainer/Label").Text).ToArray();
        upgrade = root.GetNode<NTickbox>("%Upgrades");
        Prepare(upgrade);
        var panel = root.GetNode<Control>("ViewUpgrades");
        undo.Fade(panel);
        Ignore(panel);
        Ignore(panel.GetNode<Control>("MarginContainer"));
        // Keep the live sort controls outside the clipped, scrolling card area.
        var options = content.GetNode<Control>("SortingOptions");
        int index = options.GetIndex();
        undo.Geometry(options);
        undo.Fade(options);
        undo.Remember(options, () =>
        {
            if (!options.IsInsideTree() || root.IsQueuedForDeletion() || options.GetParent() != root) return;
            options.Reparent(content, false);
            content.MoveChild(options, index);
        });
        options.Reparent(root, false);
        if (options.GetParent() != root) throw new InvalidOperationException("Cannot detach sorting header");
        Ignore(options);
        Ignore(options.GetNode<Control>("HBoxContainer"));
        Ignore(options.GetNode<Control>("SortingBg"));
        foreach (var button in sorts) Prepare(button);
    }

    public void Refresh(int count)
    {
        total = count;
        // DisplayCards resets this before every sort, including updates from the live deck.
        grid.YOffset = DeckLayout.Inset - 80;
        Update();
    }

    protected override void Align(bool resized, ref HashCode hash)
    {
        if (GodotObject.IsInstanceValid(removalCost) && removalCost!.GetParent() == root)
        {
            var box = layout.RemovalCost;
            var fit = box.Size / removalCost.Size.Max(Vector2.One);
            float zoom = Math.Min(.75f, Math.Min(fit.X, fit.Y));
            var costPosition = new Vector2(box.Position.X, box.GetCenter().Y - removalCost.Size.Y * zoom / 2);
            Fit(removalCost, new Rect2(costPosition, removalCost.Size.Max(Vector2.One) * zoom));
        }
        for (int i = 0; i < sorts.Length; i++)
        {
            Fit(sorts[i], layout.Sort(i));
            hash.Add(sorts[i].HasFocus());
            hash.Add(Hot(layout.Sort(i)));
            hash.Add(sorts[i].IsDescending);
        }
        if (priority.Count > 0) hash.Add(priority[0]);
        AlignGrid(grid, content, scroll, ref hash);
    }

    protected override void Draw()
    {
        float w = layout.Page.Width;
        float x = icon == null ? 90 : 189;
        if (icon != null) canvas.DrawTextureRect(icon, new(90, 105, 78, 78), false);
        var line = new Color(Colors.White, .3f);
        canvas.DrawLine(new(90,205), new(w - 90,205), line);
        if (chinese) canvas.Text("// " + title.En, x, 119, 222, 16, Shared.Label, Paper);
        canvas.Text(chinese ? title.Cn : title.En, x, chinese ? 159 : 144, chinese ? 220 : 355, 42, chinese ? Shared.Bold : Shared.Label, Paper);
        x += chinese ? Math.Max(150, title.Cn.Length * 45 + 36) : Shared.Label.GetStringSize(title.En, fontSize: 42).X + 35;
        canvas.DrawLine(new(x,115), new(x,174), line);
        var value = Count.ToString();
        canvas.Text(value, x + 30, 144, 160, 48, Shared.Number, Paper);
        canvas.Text(chinese ? "张" : Count == 1 ? "card" : "cards", x + 41 + Shared.Number.GetStringSize(value, fontSize: 48).X, 146, 92, 22, Shared.Body, Chip);
        for (int i = 0; i < sorts.Length; i++) Sort(i);
        if (pile == PileType.Draw)
        {
            var msg = chinese ? "按稀有度排列，不代表抽牌顺序" : "Sorted by rarity, not draw order";
            float start = w - 90 - Shared.Body.GetStringSize(msg, fontSize: 22).X;
            canvas.DrawRect(new(start - 24, 132, 8, 24), Yellow);
            canvas.Text(msg, start, 144, w - start, 22, Shared.Body, Paper);
        }
        if (Count == 0)
        {
            var y = (205 + layout.Footer) / 2;
            if (icon != null) canvas.DrawTextureRect(icon, new(layout.Mid - 64, y - 100, 128, 128), false);
            var empty = pile == PileType.Exhaust ? chinese ? "本场战斗中消耗的牌会出现在这里。" : "Cards exhausted this combat will appear here."
                : chinese ? "这里暂时没有卡牌。" : "There are no cards here yet.";
            canvas.Text(empty, 0, y + 61, w, 26, Shared.Body, Chip, Center);
        }
        else canvas.Text(note, layout.FooterNote.Position.X, layout.FooterNote.GetCenter().Y, layout.FooterNote.Size.X, 21, Shared.Body, Chip, Center);
        DrawScroll(content);
    }

    private void Sort(int i)
    {
        var box = layout.Sort(i);
        var key = priority[0];
        int active = key is SortingOrders.Ascending or SortingOrders.Descending ? 0 : Modes.CardLibraryLayout.SortKey(key).Index;
        bool focus = Hot(box) || sorts[i].HasFocus();
        Color color = active == i ? Ink : Paper;
        canvas.Cut(box, active == i ? Yellow : focus ? Muted : KeyFill, 11);
        if (focus) canvas.DrawRect(new(box.Position, new Vector2(6, box.Size.Y)), active == i ? Ink : Yellow);
        canvas.Text(labels[i], box.Position.X + 16, box.GetCenter().Y, box.Size.X - 60, 22, Shared.Bold, color);
        var center = new Vector2(box.End.X - 25, box.GetCenter().Y);
        float sign = sorts[i].IsDescending ? 1 : -1;
        canvas.DrawLine(center - new Vector2(0, 10), center + new Vector2(0, 10), color, 2, true);
        canvas.DrawPolyline([center + new Vector2(-7,sign*3), center + new Vector2(0,sign*10), center + new Vector2(7,sign*3)],color,2,true);
    }

    public override void Dispose()
    {
        DeckPatch.Views.Remove(grid);
        base.Dispose();
    }
}
