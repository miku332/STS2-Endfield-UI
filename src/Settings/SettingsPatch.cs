using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.Screens.Settings;

namespace SpireSelect.Settings;

[HarmonyPatch]
internal static class SettingsPatch
{
    [HarmonyPostfix, HarmonyPatch(typeof(NSettingsScreen), nameof(NSettingsScreen._Ready))]
    private static void Bind(NSettingsScreen __instance)
    {
        if (!UiScope.IsGameType(__instance.GetType())) return;
        var screen = __instance;
        SettingsView? view = null;
        int generation = 0;
        void Close()
        {
            generation++;
            view?.Dispose();
            view = null;
        }
        screen.SettingsClosed += Close;
        screen.TreeExiting += Close;
        screen.SettingsOpened += () =>
        {
            // Other patches register tabs and duplicate rows while OnSubmenuOpened is running.
            int opening = ++generation;
            Callable.From(() => Open(opening)).CallDeferred();
        };
        void Open(int opening)
        {
            if (opening != generation || !GodotObject.IsInstanceValid(screen) || !screen.IsInsideTree()) return;
            var language = LocManager.Instance?.Language;
            if (view != null || language is not ("zhs" or "eng")) return;
            try
            {
                view = new SettingsView(screen, language == "zhs");
                view.Attach();
            }
            catch (Exception e)
            {
                Close();
                GD.PushWarning($"[Endfield-UI] Original settings retained: {e.GetType().Name}");
            }
        }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(NSettingsScreen), nameof(NSettingsScreen.GetSettingTipPosition))]
    private static void Tip(Control __0, ref Vector2 __result)
    {
        for (Node? node = __0; node != null; node = node.GetParent())
        {
            if (node is not NSettingsScreen screen) continue;
            if (screen.GetNodeOrNull<Control>("SpireSettings") is { Visible: true })
                __result = new(Math.Max(8, __0.GlobalPosition.X - 374), __0.GlobalPosition.Y - 60);
            break;
        }
    }
}
