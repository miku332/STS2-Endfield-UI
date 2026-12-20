using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.Screens.ModdingScreen;

namespace SpireSelect.Settings;

[HarmonyPatch]
internal static class ModdingPatch
{
    private static readonly Dictionary<NModdingScreen, ModdingView> Views = new();

    [HarmonyPostfix, HarmonyPatch(typeof(NModdingScreen), nameof(NModdingScreen.OnSubmenuOpened))]
    private static void Open(NModdingScreen __instance)
    {
        if (!UiScope.IsGameType(__instance.GetType())) return;
        var screen = __instance;
        var language = LocManager.Instance?.Language;
        if (language is not ("zhs" or "eng") || Views.ContainsKey(screen)) return;
        void Close()
        {
            screen.SubmenuClosed -= Close;
            screen.TreeExiting -= Close;
            if (Views.Remove(screen, out var view)) view.Dispose();
        }
        try
        {
            var view = new ModdingView(screen, language == "zhs", Close);
            Views.Add(screen, view);
            screen.SubmenuClosed += Close;
            screen.TreeExiting += Close;
            view.Attach();
        }
        catch (Exception e)
        {
            if (Views.ContainsKey(screen)) Close();
            GD.PushWarning($"[Endfield-UI] Original mod settings retained: {e.GetType().Name}");
        }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(NModdingScreen), nameof(NModdingScreen.OnRowSelected))]
    private static void Select(NModdingScreen __instance, NModMenuRow __0)
    {
        if (Views.TryGetValue(__instance, out var view)) view.Select(__0);
    }
}
