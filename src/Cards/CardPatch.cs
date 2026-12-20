using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.UI;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;

namespace SpireSelect.Cards;

[HarmonyPatch]
internal static class CardPatch
{
    // Cards are pooled and can move between holders without running _Ready again.
    private static readonly ConditionalWeakTable<NCard, CardView> Views = new();

    [HarmonyPostfix, HarmonyPatch(typeof(NCard), nameof(NCard.UpdateVisuals))]
    private static void Refresh(NCard __instance)
    {
        var card = __instance;
        try
        {
            if (!card.IsNodeReady() || card.Model == null || card.Visibility != ModelVisibility.Visible ||
                card.Model.Rarity == CardRarity.Ancient || LocManager.Instance?.Language is not ("zhs" or "eng"))
            {
                Release(card);
                return;
            }
            if (!Views.TryGetValue(card, out var view))
            {
                view = new CardView(card);
                Views.Add(card, view);
                view.Attach();
            }
            view.Refresh();
        }
        catch (Exception error) { Failed(card, error); }
    }

    [HarmonyPrefix, HarmonyPatch(typeof(NCard), "Reload")]
    private static void BeforeReload(NCard __instance) => Release(__instance);

    [HarmonyPrefix, HarmonyPatch(typeof(NCard), nameof(NCard.OnFreedToPool))]
    private static void Release(NCard __instance)
    {
        if (Views.TryGetValue(__instance, out var view) && Views.Remove(__instance)) view.Dispose();
    }

    internal static void Failed(NCard card, Exception error)
    {
        Release(card);
        GD.PushWarning($"[Endfield-UI] Original card retained: {error.GetType().Name}");
    }

    // Playability previews refresh both cost colors without calling UpdateVisuals.
    [HarmonyPostfix, HarmonyPatch(typeof(NCard), nameof(NCard.SetPretendCardCanBePlayed))]
    private static void PreviewCosts(NCard __instance)
    {
        if (!Views.TryGetValue(__instance, out var view)) return;
        try { view.UpdateFace(); }
        catch (Exception error) { Failed(__instance, error); }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(NCardHolder), "OnFocus")]
    private static void Focus(NCardHolder __instance) => SetFocus(__instance, true);

    [HarmonyPostfix, HarmonyPatch(typeof(NPreviewCardHolder), "OnFocus")]
    private static void PreviewFocus(NPreviewCardHolder __instance) => SetFocus(__instance, true);

    [HarmonyPostfix, HarmonyPatch(typeof(NCardHolder), "OnUnfocus")]
    private static void Blur(NCardHolder __instance) => SetFocus(__instance, false);

    private static void SetFocus(NCardHolder holder, bool focused)
    {
        if (holder.CardNode is not { } card || !Views.TryGetValue(card, out var view)) return;
        try { view.SetFocus(focused); }
        catch (Exception error) { Failed(card, error); }
    }
}
