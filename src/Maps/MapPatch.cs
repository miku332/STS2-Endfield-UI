using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Runs;

namespace SpireSelect.Maps;

[HarmonyPatch(typeof(NMapScreen))]
internal static class MapPatch
{
    private static readonly ConditionalWeakTable<NMapScreen, MapView> Views = new();

    [HarmonyPostfix, HarmonyPatch(nameof(NMapScreen.Initialize))]
    private static void Initialize(NMapScreen __instance, RunState __0) => Bind(__instance, __0, false);

    // Open also runs for a reused screen, without another Initialize or SetMap.
    [HarmonyPostfix, HarmonyPatch(nameof(NMapScreen.Open))]
    private static void OnOpened(NMapScreen __instance, RunState ____runState) => Bind(__instance, ____runState, true);

    internal static void Bind(NMapScreen screen, RunState run, bool opening)
    {
        try
        {
            if (!UiScope.IsGameType(screen.GetType())) return;
            var language = LocManager.Instance?.Language;
            if (language is not ("zhs" or "eng")) { Release(screen); return; }
            if (!screen.IsInsideTree() || screen.IsQueuedForDeletion()) return;
            bool zh = language == "zhs";
            if (Views.TryGetValue(screen, out var view) && !view.Matches(run, zh))
            {
                Release(screen);
                view = null;
            }
            if (view == null)
            {
                view = new MapView(screen, run, zh);
                Views.Add(screen, view);
                view.Attach();
                GD.Print("[Endfield-UI] Map UI attached");
            }
            if (opening) view.Refresh();
        }
        catch (Exception error) { Release(screen, error); }
    }

    internal static void Release(NMapScreen screen, Exception? error = null)
    {
        if (Views.TryGetValue(screen, out var view) && Views.Remove(screen)) view.Dispose();
        if (error != null) GD.PushWarning($"[Endfield-UI] Map UI disabled: {error.GetType().Name}");
    }

    [HarmonyPrefix, HarmonyPatch(nameof(NMapScreen.SetMap))]
    private static void BeforeSetMap(NMapScreen __instance)
    {
        if (!Views.TryGetValue(__instance, out var view)) return;
        try { view.UpdateAct(); }
        catch (Exception error) { Release(__instance, error); }
    }
}
