using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Events.Custom.CrystalSphereEvent;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Events.Custom.CrystalSphere;

namespace SpireSelect.Events;

[HarmonyPatch]
internal static class CrystalSpherePatch
{
    private static readonly System.Reflection.FieldInfo? Entity = AccessTools.Field(typeof(NCrystalSphereScreen), "_entity");
    private static readonly ConditionalWeakTable<NProceedButton, NCrystalSphereScreen> Buttons = new();

    [HarmonyPostfix, HarmonyPatch(typeof(NCrystalSphereScreen), nameof(NCrystalSphereScreen._Ready))]
    private static void AfterReady(NCrystalSphereScreen __instance)
    {
        var undo = new Restore();
        try
        {
            var lang = LocManager.Instance?.Language;
            if (lang is not ("zhs" or "eng") || __instance.GetType() != typeof(NCrystalSphereScreen) ||
                Entity?.GetValue(__instance) is not CrystalSphereMinigame game || game.DivinationCount is not (3 or 6)) return;
            var button = EventView.Need<NProceedButton>(__instance, "ProceedButton");
            var view = new CrystalSphereView(__instance, undo, lang == "zhs");
            view.Attach(game, button);
            Buttons.Add(button, __instance);
            undo.Remember(button, () => Buttons.Remove(button));
            __instance.TreeExiting += undo.Dispose;
            undo.Remember(__instance, () => __instance.TreeExiting -= undo.Dispose);
            GD.Print("[Endfield-UI] Crystal sphere UI attached");
        }
        catch (Exception error)
        {
            undo.Dispose();
            GD.PushWarning($"[Endfield-UI] Original crystal sphere UI retained: {error.GetType().Name}");
        }
    }

    // Only override the end point of the original slide-in on this event's own button.
    [HarmonyPostfix, HarmonyPatch(typeof(NProceedButton), "get_ShowPos")]
    private static void Show(NProceedButton __instance, ref Vector2 __result)
    {
        if (Buttons.TryGetValue(__instance, out var screen))
            __result = CrystalSpherePaint.ProceedPosition(screen.Size);
    }
}
