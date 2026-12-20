using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using static SpireSelect.UiTheme;

namespace SpireSelect.Cards;

[HarmonyPatch(typeof(NChooseABundleSelectionScreen), nameof(NChooseABundleSelectionScreen._Ready))]
internal static class BundlePatch
{
    [HarmonyPostfix]
    private static void Ready(NChooseABundleSelectionScreen __instance)
    {
        if (LocManager.Instance?.Language is not ("zhs" or "eng")) return;
        BundleView? view = null;
        try
        {
            var row = __instance.GetNode<Control>("BundleRow");
            var packs = row.GetChildren().OfType<NCardBundle>().ToArray();
            if (packs.Length != row.GetChildCount() || packs.Length is < 1 or > 4 ||
                packs.Any(p => p.CardNodes.Count is < 1 or > 6 || p.CardNodes.Count != p.Bundle.Count)) return;
            view = new BundleView(__instance, packs, LocManager.Instance.Language == "zhs");
            view.Mount();
        }
        catch (Exception error)
        {
            if (view != null) view.Fail(error);
            else GD.PushWarning($"[Endfield-UI] Original card packs retained: {error.GetType().Name}");
        }
    }
}

internal readonly struct BundleLayout(DeckLayout page, int groups, int largest)
{
    private float Gap => groups <= 2 ? 82 : 36;
    private float Width => Math.Min(830, (page.Page.Width - 192 - Gap * (groups - 1)) / groups);
    public float Zoom => Math.Min(.88f, (Width - 32) / (largest * 330 - 30));
    public Rect2 Area(int index)
    {
        float x = page.Mid + (index - (groups - 1) * .5f) * (Width + Gap);
        float height = 112 + Zoom * 422;
        // Skip slides down from 272 units below the viewport centre.
        float top = Math.Min((page.Footer + 205 - height) / 2, page.Page.Height / 2 + 252 - height);
        return new(x - Width / 2, top, Width, height);
    }
    public Vector2 Card(int group, int index, int count) => Area(group).GetCenter() +
        new Vector2((index - (count - 1) * .5f) * Zoom * 330, 24);
}

internal sealed class BundleView(Control screen, NCardBundle[] packs, bool zh) : ActionOverlay(screen, zh)
{
    private readonly Control panel = screen.GetNode<Control>("BundlePreviewContainer");
    private readonly Control cards = screen.GetNode<Control>("BundlePreviewContainer/Cards");
    private readonly Control banner = screen.GetNode<Control>("Banner");
    private readonly ColorRect[] backgrounds = new ColorRect[packs.Length];
    private readonly int largest = packs.Max(p => p.CardNodes.Count);
    private readonly List<NPreviewCardHolder> visibleCards = [];
    private BundleLayout groups;
    private string source = "";
    private Texture2D? icon;
    protected override int Count => packs.Length;

    public void Mount()
    {
        Rewards.CardRewardView.Attach(root.GetNode<NChoiceSelectionSkipButton>("SkipButton"), Rewards.CardRewardView.Skip);
        undo.Fade(banner);
        if (packs.Length == 2 && packs.All(p => p.Bundle.Count == 3) &&
            packs[0].Bundle[0].Owner?.Relics.LastOrDefault() is ScrollBoxes relic)
        {
            source = relic.Title.GetFormattedText() + " · ";
            icon = relic.Icon;
        }
        for (int i = 0; i < packs.Length; i++)
        {
            var pack = packs[i];
            undo.Geometry(pack);
            undo.Geometry(pack.Hitbox);
            pack.Hitbox.PivotOffset = Vector2.Zero;
            foreach (var card in pack.CardNodes)
            {
                var position = card.Position;
                var scale = card.Scale;
                var tint = card.Modulate;
                undo.Remember(card, () =>
                {
                    // Confirmed cards can already be flying into the deck outside this screen.
                    if (!GodotObject.IsInstanceValid(pack) || !pack.IsAncestorOf(card)) return;
                    card.Position = position;
                    card.Scale = scale;
                    card.Modulate = tint;
                });
            }
            var bg = new ColorRect { MouseFilter = Control.MouseFilterEnum.Ignore };
            backgrounds[i] = bg;
            root.AddChild(bg);
            undo.Remember(bg, () => { bg.Hide(); bg.QueueFree(); });
            root.MoveChild(bg, 0);
        }
        MountActions();
    }

    private bool HotPack(int index) => Hot(groups.Area(index)) || packs[index].Hitbox.HasFocus();

    protected override void Align(bool resized, ref HashCode hash)
    {
        bool active = Browsing(ref hash);
        bool preview = panel.Visible;
        hash.Add(preview);
        foreach (var bg in backgrounds) bg.Visible = active && !preview;
        // The native entrance animation writes the banner alpha on each frame.
        banner.Modulate = Colors.Transparent;
        if (!active) return;
        if (preview)
        {
            visibleCards.Clear();
            for (int i = 0; i < cards.GetChildCount(); i++)
            {
                if (cards.GetChild(i) is NPreviewCardHolder holder && !holder.IsQueuedForDeletion() &&
                    holder.CardNode is { } node && GodotObject.IsInstanceValid(node) && node.GetParent() == holder)
                    visibleCards.Add(holder);
            }
            int count = visibleCards.Count;
            hash.Add(count);
            for (int i = 0; i < count; i++)
            {
                var holder = visibleCards[i];
                var node = holder.CardNode!;
                if (node.Position != Vector2.Zero) node.Position = Vector2.Zero;
                if (node.Scale != Vector2.One) node.Scale = Vector2.One;
                // The native focus chain is ordered from right to left.
                Place(holder, Page.Row(count - 1 - i, count), Page.RowScale(count));
            }
            return;
        }
        groups = new(layout, packs.Length, largest);
        for (int i = 0; i < packs.Length; i++)
        {
            var pack = packs[i];
            var area = groups.Area(i);
            Place(pack, area.GetCenter(), groups.Zoom);
            Fit(pack.Hitbox, area);
            bool hot = HotPack(i);
            hash.Add(hot);
            var bg = backgrounds[i];
            bg.Position = area.Position * layout.Page.Scale;
            bg.Size = area.Size * layout.Page.Scale;
            bg.Color = new Color(Bar, hot ? .90f : .65f);
            int n = pack.CardNodes.Count;
            for (int j = 0; j < n; j++)
            {
                var node = pack.CardNodes[j];
                if (!pack.IsAncestorOf(node)) continue;
                Place(node, groups.Card(i, j, n), groups.Zoom);
                if (node.Modulate != Colors.White) node.Modulate = Colors.White;
            }
        }
    }

    protected override void Draw()
    {
        if (panel.Visible)
        {
            Header("确认卡牌包", "CONFIRM PACK", T($"共 {visibleCards.Count} 张", $"{visibleCards.Count} cards"));
            Note(T("点击卡牌查看详情", "Select a card to inspect it"));
            return;
        }
        Header("选择卡牌包", "CHOOSE A PACK", source + T("选择 1 组加入牌组。", "Choose one pack to add to your deck."), icon);
        for (int i = 0; i < packs.Length; i++)
        {
            var area = groups.Area(i);
            bool hot = HotPack(i);
            var color = hot ? Yellow : new Color(Paper, .35f);
            canvas.DrawLine(area.Position, new(area.End.X, area.Position.Y), color, hot ? 3 : 1);
            canvas.DrawLine(new(area.Position.X, area.End.Y), area.End, color, hot ? 3 : 1);
            float x = area.Position.X + 26, y = area.Position.Y + 44;
            if (hot) canvas.DrawLine(new(x, y+14), new(x+9, y-14), Yellow, 7, true);
            canvas.Text(T($"第{"一二三四"[i]}组", $"Pack {i+1}"), x+26,y,100,28,Shared.Bold,Paper);
            int n = packs[i].CardNodes.Count;
            canvas.Text(T($"{n} 张", $"{n} cards"),x+135,y,135,21,Shared.Body,Chip);
        }
        Note(T("点击卡牌包查看详情", "Select a pack to preview it"));
    }
}
