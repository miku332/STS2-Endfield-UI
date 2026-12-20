using System.Reflection;
using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Nodes.Events.Custom.CrystalSphere;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Rewards;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;

namespace SpireSelect.Rewards;

[HarmonyPatch]
internal static class RewardsPatch
{
    private static readonly FieldInfo? Set = AccessTools.Field(typeof(NRewardsScreen), "_rewardsSet");
    private static readonly ConditionalWeakTable<Control, object> Styled = new();

    internal static void Mark(Control node, Restore undo)
    {
        Styled.Add(node, new object());
        undo.Remember(node, () => Styled.Remove(node));
    }

    [HarmonyPostfix, HarmonyPatch(typeof(NCardRewardSelectionScreen), nameof(NCardRewardSelectionScreen._Ready))]
    private static void CardTitle(NCardRewardSelectionScreen __instance) =>
        CardRewardView.Attach(__instance, CardRewardView.Title);

    // RefreshOptions replaces the buttons even when the screen stays open.
    [HarmonyPostfix, HarmonyPatch(typeof(NCardRewardAlternativeButton), nameof(NCardRewardAlternativeButton._Ready))]
    private static void Alternative(NCardRewardAlternativeButton __instance) =>
        CardRewardView.Attach(__instance, CardRewardView.Button);

    // OfferCustom leaves Room unset for events, shops, rest sites and relics alike.
    // Only the sphere offers its rewards above another overlay in the base game.
    private static readonly HashSet<Type> RewardEvents = new()
    {
        typeof(BattlewornDummy), typeof(BrainLeech), typeof(ColorfulPhilosophers), typeof(CrystalSphere),
        typeof(DrowningBeacon), typeof(EndlessConveyor), typeof(PotionCourier), typeof(PunchOff),
        typeof(TheFutureOfPotions), typeof(TheLegendsWereTrue), typeof(Trial), typeof(WarHistorianRepy),
        typeof(Wellspring), typeof(WhisperingHollow), typeof(WuppyInTrouble)
    };

    public static bool IsEventReward(Type? eventType, Type? previousOverlay, int count, bool mandatory) =>
        count > 0 && !mandatory && eventType != null && RewardEvents.Contains(eventType) &&
        (previousOverlay == null || (eventType == typeof(CrystalSphere) && previousOverlay == typeof(NCrystalSphereScreen)));

    // The native screen starts tweening the proceed button before creating the reward rows.
    [HarmonyPrefix, HarmonyPatch(typeof(NRewardsScreen), nameof(NRewardsScreen._Ready))]
    private static void PrepareScreen(NRewardsScreen __instance, out RewardsView? __state)
    {
        __state = null;
        try
        {
            var lang = LocManager.Instance?.Language;
            if (lang is not ("zhs" or "eng") || __instance.GetType() != typeof(NRewardsScreen) ||
                Set?.GetValue(__instance) is not RewardsSet set ||
                set.Rewards.Any(r => RewardLayout.Category(r.GetType()) == null)) return;
            bool combat = set.Room is CombatRoom;
            if (!combat && (set.Room != null || set.Player.RunState.CurrentRoom is not EventRoom room ||
                !IsEventReward(room.CanonicalEvent.GetType(), NOverlayStack.Instance?.Peek()?.GetType(),
                    set.Rewards.Count, set.DisallowSkipping))) return;
            __state = new RewardsView(__instance, lang == "zhs", !combat);
            __state.AttachProceed();
        }
        catch (Exception error) { __state?.Fail(error); __state = null; }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(NRewardsScreen), nameof(NRewardsScreen._Ready))]
    private static void Ready(RewardsView? __state)
    {
        if (__state == null) return;
        try { __state.AttachRows(); }
        catch (Exception error) { __state.Fail(error); }
    }

    [HarmonyPrefix, HarmonyPatch(typeof(NHoverTipSet), nameof(NHoverTipSet.SetAlignment),
        new[] { typeof(Control), typeof(HoverTipAlignment) })]
    private static bool AlignRewardTip(NHoverTipSet __instance, Control __0, HoverTipAlignment __1)
    {
        if (__0 is not NRewardButton button || __1 != HoverTipAlignment.Left || !Styled.TryGetValue(button, out _))
            return true;
        try
        {
            var rect = button.GetGlobalRect();
            bool scrolling = button.GetParent<Control>().Size.Y >= RewardLayout.ScrollHeight;
            // Keep the tooltip clear of the native proceed button on narrow screens.
            float gap = RewardLayout.TipGap(scrolling);
            bool right = RewardLayout.TipFitsRight(rect.End.X, button.GetViewportRect().Size.X, scrolling);
            if (!right) rect.Position -= new Vector2(24, 0);
            rect.Size += new Vector2(right ? gap : 24, 0);
            __instance.SetAlignment(rect, right ? HoverTipAlignment.Right : HoverTipAlignment.Left);
            __instance.SetFollowOwner();
            return false;
        }
        catch (Exception error)
        {
            GD.PushWarning($"[Endfield-UI] Original reward tooltip alignment retained: {error.GetType().Name}");
            return true;
        }
    }
}
