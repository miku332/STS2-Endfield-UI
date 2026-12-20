using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;

namespace SpireSelect;

[HarmonyPatch]
internal static class TransitionPatch
{
    private static TransitionView? active;

    [HarmonyPrepare]
    private static bool Supported()
    {
        Type[] fade = [typeof(float), typeof(string), typeof(CancellationToken?)];
        return AccessTools.DeclaredMethod(typeof(NGame), "LaunchMainMenu", [typeof(bool)])?.ReturnType == typeof(Task) &&
            AccessTools.DeclaredMethod(typeof(NTransition), "FadeIn", fade)?.ReturnType == typeof(Task) &&
            AccessTools.DeclaredMethod(typeof(NTransition), "FadeOut", fade)?.ReturnType == typeof(Task) &&
            AccessTools.DeclaredMethod(typeof(NTransition), "RoomFadeIn", [typeof(bool)])?.ReturnType == typeof(Task) &&
            AccessTools.DeclaredMethod(typeof(NTransition), "RoomFadeOut", Type.EmptyTypes)?.ReturnType == typeof(Task);
    }

    // Attach during initial asset loading, after the game has read language and motion settings.
    [HarmonyPostfix, HarmonyPatch(typeof(NGame), "LaunchMainMenu")]
    private static void Startup(NGame __instance, Task __result)
    {
        if (!__result.IsCompleted && active == null) Begin(__instance.Transition, __result, startup: true);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(NTransition), nameof(NTransition.FadeOut))]
    private static void Close(NTransition __instance, float __0, Task __result) =>
        Begin(__instance, __result, duration: __0);

    [HarmonyPostfix, HarmonyPatch(typeof(NTransition), nameof(NTransition.FadeIn))]
    private static void Reveal(NTransition __instance, float __0, Task __result) =>
        Begin(__instance, __result, opening: true, duration: __0);

    [HarmonyPostfix, HarmonyPatch(typeof(NTransition), nameof(NTransition.RoomFadeOut))]
    private static void CloseRoom(NTransition __instance, Task __result) => Begin(__instance, __result, room: true);

    [HarmonyPostfix, HarmonyPatch(typeof(NTransition), nameof(NTransition.RoomFadeIn))]
    private static void RevealRoom(NTransition __instance, bool __0, Task __result) =>
        Begin(__instance, __result, room: true, opening: true, duration: __0 ? .8f : 0);

    private static void Begin(NTransition screen, Task task, bool room = false, bool opening = false,
        float duration = .8f, bool startup = false)
    {
        try
        {
            if (!UiScope.IsGameType(screen.GetType())) return;
            var language = LocManager.Instance?.Language;
            if (duration <= 0 || task.IsFaulted || task.IsCanceled || (opening && task.IsCompleted) ||
                !screen.IsVisibleInTree() || language is not ("zhs" or "eng") || !ButtonPatch.Motion ||
                SaveManager.Instance.PrefsSave.FastMode == FastModeType.Instant ||
                screen.Material is not ShaderMaterial || screen.GetNodeOrNull<ColorRect>("SimpleTransition") is not { } simple)
            {
                Stop();
                return;
            }
            if (active?.Screen != screen)
            {
                Stop();
                active = new TransitionView(screen, simple, Stop);
                active.Attach();
            }
            active.Start(task, room, opening, duration, startup, language == "zhs",
                SaveManager.Instance.PrefsSave.FastMode == FastModeType.Fast);
        }
        catch (Exception e) { Stop(); GD.PushWarning($"[Endfield-UI] Original transition retained: {e.GetType().Name}"); }
    }

    private static void Stop()
    {
        var old = active;
        active = null;
        old?.Dispose();
    }
}
