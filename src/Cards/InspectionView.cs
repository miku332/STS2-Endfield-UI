using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Screens;
using static SpireSelect.UiTheme;

namespace SpireSelect.Cards;

// The game reuses the inspector for the deck, compendium, shop and history.
[HarmonyPatch(typeof(NInspectCardScreen), "UpdateCardDisplay")]
internal static class InspectionPatch
{
    internal static readonly ConditionalWeakTable<NInspectCardScreen, InspectionView> Views = new();
    private static readonly System.Reflection.FieldInfo? Index = AccessTools.Field(typeof(NInspectCardScreen), "_index");
    private static readonly System.Reflection.FieldInfo? Cards = AccessTools.Field(typeof(NInspectCardScreen), "_cards");

    [HarmonyPostfix]
    private static void Display(NInspectCardScreen __instance)
    {
        var screen = __instance;
        InspectionView? view = null;
        try
        {
            if (!screen.Visible || LocManager.Instance?.Language is not ("zhs" or "eng") ||
                Cards?.GetValue(screen) is not List<CardModel> cards || Index?.GetValue(screen) is not int index ||
                index < 0 || index >= cards.Count) return;
            if (!Views.TryGetValue(screen, out view))
            {
                view = new InspectionView(screen, LocManager.Instance.Language == "zhs");
                Views.Add(screen, view);
                view.Mount();
            }
            view.Display(cards[index], index, cards.Count);
        }
        catch (Exception error)
        {
            if (view != null) view.Fail(error);
            else GD.PushWarning($"[Endfield-UI] Original inspector retained: {error.GetType().Name}");
        }
    }
}

// Open creates a second tween after UpdateCardDisplay. Keep the screen fade, but
// stop the native spring before it can override the fitted size for a single frame.
[HarmonyPatch(typeof(NInspectCardScreen), nameof(NInspectCardScreen.Open))]
internal static class InspectionOpenPatch
{
    private static readonly System.Reflection.FieldInfo? CardTween = AccessTools.Field(typeof(NInspectCardScreen), "_cardTween");

    [HarmonyPostfix]
    private static void Opened(NInspectCardScreen __instance)
    {
        if (!InspectionPatch.Views.TryGetValue(__instance, out var view)) return;
        try
        {
            if (CardTween?.GetValue(__instance) is Tween tween && tween.IsValid())
                view.FinishOpen(tween);
        }
        catch (Exception error) { view.Fail(error); }
    }
}

internal sealed class InspectionView(NInspectCardScreen screen, bool zh) : DeckOverlay(screen, zh)
{
    private readonly NCard card = screen.GetNode<NCard>("Card");
    private readonly NButton left = screen.GetNode<NButton>("LeftArrow");
    private readonly NButton right = screen.GetNode<NButton>("RightArrow");
    private readonly NButton shade = screen.GetNode<NButton>("Backstop");
    private NCard? original;
    private int index, total;
    protected override int Count => total;

    public void Mount()
    {
        upgrade = root.GetNode<NTickbox>("%Upgrade");
        Prepare(upgrade);
        undo.Geometry(card);
        foreach (var button in new[] { left, right })
        {
            undo.Geometry(button);
            button.PivotOffset = Vector2.Zero;
            // The open and close tweens write the button's modulation directly.
            undo.Fade(button.GetNode<Control>("TextureRect"));
        }
        Frost(shade, .19f);
        root.VisibilityChanged += Visibility;
        undo.Remember(root, () => root.VisibilityChanged -= Visibility);
        Attach();
    }

    public void FinishOpen(Tween tween)
    {
        tween.Kill();
        card.Modulate = Colors.White;
        Update();
    }

    private void Visibility()
    {
        if (!root.Visible) Dispose();
    }

    public void Display(CardModel model, int current, int count)
    {
        if (disposed) return;
        index = current;
        total = count;
        ReleaseOriginal();
        if (upgrade is { Visible: true, IsTicked: true } && card.Model is { IsUpgraded: true })
        {
            // Only the copy is downgraded. The game's right-hand preview remains authoritative.
            var copy = (CardModel)model.MutableClone();
            if (ReferenceEquals(copy, model)) throw new InvalidOperationException("Missing independent card preview");
            if (copy.IsUpgraded) CardCmd.RemoveAllUpgrades(copy);
            if (!copy.IsUpgraded)
            {
                original = NCard.Create(copy) ?? throw new InvalidOperationException("Cannot create base card");
                root.AddChild(original);
                original.UpdateVisuals(PileType.None, CardPreviewMode.Normal);
                original.SetPortraitTexture(copy.BigPortrait);
                NHoverTipSet.Remove(root);
            }
        }
        Update();
        canvas.QueueRedraw();
    }

    private void ReleaseOriginal()
    {
        if (original == null) return;
        var previous = original;
        original = null;
        if (!GodotObject.IsInstanceValid(previous)) return;
        previous.Hide();
        previous.QueueFreeSafely();
    }

    protected override void Align(bool resized, ref HashCode hash)
    {
        bool compare = original != null;
        void Position(NCard node, bool before)
        {
            var pos = layout.Card(compare, before) * layout.Page.Scale;
            var scale = Vector2.One * (layout.Page.Scale * DeckLayout.Magnification(compare));
            if (!node.Scale.IsEqualApprox(scale)) node.Scale = scale;
            if (!node.Position.IsEqualApprox(pos)) node.Position = pos;
        }
        Position(card, false);
        if (original != null)
        {
            Position(original, true);
            original.Modulate = card.Modulate;
        }
        Fit(left, layout.Arrow(false));
        Fit(right, layout.Arrow(true));
        hash.Add(index);
        hash.Add(compare);
        hash.Add(left.Visible);
        hash.Add(right.Visible);
        hash.Add(Hot(layout.Arrow(false)));
        hash.Add(Hot(layout.Arrow(true)));
    }

    protected override void Draw()
    {
        // The original inspector closes via its full-screen backstop, not a separate button.
        canvas.Text(chinese ? "点击空白处返回" : "Click outside the card to return", 90, layout.Footer + 50,
            470, 21, Shared.Body, Chip);
        bool compare = original != null;
        var title = compare ? "UPGRADE PREVIEW" : "CARD INSPECTION";
        canvas.Text("// " + title, 90, 61, 480, 16, Shared.Label, Paper);
        canvas.Text(chinese ? compare ? "升级对比" : "卡牌详情" : compare ? "Upgrade Preview" : "Card Details",
            90, 97, 500, 38, Shared.Bold, Paper);
        var suffix = $" / {total}";
        float w = Shared.Number.GetStringSize(suffix, fontSize: 30).X;
        canvas.Text(suffix, layout.Page.Width - 90 - w, 91, w + 2, 30, Shared.Number, Chip);
        canvas.Text((index + 1).ToString(), layout.Page.Width - 300 - w, 87, 200, 46, Shared.Number, Paper, Right);
        if (left.Visible) Arrow(false);
        if (right.Visible) Arrow(true);
        if (!compare) return;
        var before = layout.Card(true, true);
        var after = layout.Card(true);
        canvas.Text(chinese ? "升级前" : "Before", before.X - 200, before.Y - 357, 400, 26, Shared.Bold, Paper, Center);
        canvas.Text(chinese ? "升级后" : "After", after.X - 200, after.Y - 357, 400, 26, Shared.Bold, Paper, Center);
        // Keep the comparison mark distinct from the interactive page controls.
        ComparisonArrow(new(layout.Mid, after.Y));
    }

    private void Arrow(bool next)
    {
        var box = layout.Arrow(next);
        bool hot = Hot(box);
        canvas.Cut(box, hot ? Yellow : KeyFill, 14);
        int dx = next ? 9 : -9;
        var a = box.GetCenter();
        canvas.DrawPolyline([a + new Vector2(-dx,-19),a + new Vector2(dx,0),a + new Vector2(-dx,19)], hot ? Ink : Paper, 3, true);
    }

    public override void Dispose()
    {
        InspectionPatch.Views.Remove(screen);
        try { ReleaseOriginal(); }
        finally { base.Dispose(); }
    }
}
