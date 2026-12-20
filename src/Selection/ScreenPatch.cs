using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Nodes.Screens.Blitz;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using MegaCrit.Sts2.Core.Nodes.Screens.Dread;

namespace SpireSelect.Selection;

[HarmonyPatch]
internal static class ScreenPatch
{
    // Submenus are cached. Never keep the game or an old lobby alive after a pop.
    private static readonly ConditionalWeakTable<NSubmenu, Session> Sessions = new();

    [HarmonyPostfix, HarmonyPatch(typeof(NCharacterSelectScreen), nameof(NCharacterSelectScreen.OnSubmenuOpened))]
    private static void OpenStandard(NCharacterSelectScreen __instance) => Open(__instance);

    [HarmonyPostfix, HarmonyPatch(typeof(NCharacterSelectScreen), nameof(NCharacterSelectScreen._Process))]
    private static void TickStandard(NCharacterSelectScreen __instance) => Tick(__instance, __instance.Lobby);

    [HarmonyPrefix, HarmonyPatch(typeof(NCharacterSelectScreen), nameof(NCharacterSelectScreen.OnSubmenuClosed))]
    private static void CloseStandard(NCharacterSelectScreen __instance) => Close(__instance);

    public static bool SupportsChallenge(NetGameType type) =>
        type is NetGameType.Singleplayer or NetGameType.Host or NetGameType.Client;

    [HarmonyPostfix, HarmonyPatch(typeof(NBlitzScreen), nameof(NBlitzScreen.OnSubmenuOpened))]
    private static void OpenBlitz(NBlitzScreen __instance)
    {
        if (__instance.Lobby is { } lobby && SupportsChallenge(lobby.NetService.Type)) Open(__instance);
        else Close(__instance);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(NBlitzScreen), nameof(NBlitzScreen._Process))]
    private static void TickBlitz(NBlitzScreen __instance) => Tick(__instance, __instance.Lobby);

    [HarmonyPrefix, HarmonyPatch(typeof(NBlitzScreen), nameof(NBlitzScreen.OnSubmenuClosed))]
    private static void CloseBlitz(NBlitzScreen __instance) => Close(__instance);

    [HarmonyPostfix, HarmonyPatch(typeof(NDreadScreen), nameof(NDreadScreen.OnSubmenuOpened))]
    private static void OpenDread(NDreadScreen __instance)
    {
        if (__instance.Lobby is { } lobby && SupportsChallenge(lobby.NetService.Type)) Open(__instance);
        else Close(__instance);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(NDreadScreen), nameof(NDreadScreen._Process))]
    private static void TickDread(NDreadScreen __instance) => Tick(__instance, __instance.Lobby);

    [HarmonyPrefix, HarmonyPatch(typeof(NDreadScreen), nameof(NDreadScreen.OnSubmenuClosed))]
    private static void CloseDread(NDreadScreen __instance) => Close(__instance);

    private static void Open(NSubmenu screen)
    {
        if (!UiScope.IsGameType(screen.GetType())) return;
        Close(screen);
        if (LocManager.Instance?.Language is "zhs" or "eng")
            Sessions.Add(screen, new Session());
    }

    private static void Tick(NSubmenu screen, StartRunLobby? lobby)
    {
        if (!Sessions.TryGetValue(screen, out var state) || state.Failed ||
            lobby == null || !screen.IsVisibleInTree()) return;
        try
        {
            state.View ??= new SelectionView(screen, lobby, state.Fail);
            state.View.Update();
        }
        catch (Exception error) { state.Fail(error); }
    }

    private static void Close(NSubmenu screen)
    {
        if (Sessions.TryGetValue(screen, out var state))
        {
            Sessions.Remove(screen);
            state.View?.Dispose();
        }
    }

    private sealed class Session
    {
        public SelectionView? View;
        public bool Failed;

        public void Fail(Exception error)
        {
            if (Failed) return;
            Failed = true;
            GD.PushWarning($"[Endfield-UI] Restoring original screen: {error.GetType().Name}");
            View?.Dispose();
        }
    }
}
