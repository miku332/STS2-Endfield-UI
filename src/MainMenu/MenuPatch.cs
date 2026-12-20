using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;

namespace SpireSelect.MainMenu;

[HarmonyPatch(typeof(NMainMenu), nameof(NMainMenu._Ready))]
internal static class MenuPatch
{
    [HarmonyPostfix]
    private static void Ready(NMainMenu __instance)
    {
        if (!UiScope.IsGameType(__instance.GetType())) return;
        // Wait for scene initialization and the first VBox sort before touching controls.
        Callable.From(() =>
        {
            if (!GodotObject.IsInstanceValid(__instance) || !__instance.IsInsideTree()) return;
            MenuView? view = null;
            try
            {
                view = new MenuView(__instance);
                view.Attach();
            }
            catch (Exception e)
            {
                view?.Dispose();
                GD.PushWarning($"[Endfield-UI] Original menu retained: {e.GetType().Name}");
            }
        }).CallDeferred();
    }
}
