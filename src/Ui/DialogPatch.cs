using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Ftue;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Screens.ModdingScreen;

namespace SpireSelect;

[HarmonyPatch]
internal static class DialogPatch
{
    private const string TimeoutMarker = "spire_network_timeout";
    private static string Key(LocString value) => value.LocTable + "/" + value.LocEntryKey;

    // NErrorPopup stores only formatted strings after creation. Identify the original keys here.
    [HarmonyPostfix, HarmonyPatch(typeof(NErrorPopup), nameof(NErrorPopup.Create),
        new[] { typeof(LocString), typeof(LocString), typeof(LocString), typeof(bool) })]
    private static void MarkTimeout(NErrorPopup? __result, LocString __0, LocString __1, LocString? __2, bool __3)
    {
        if (__result == null || __2 != null || __3) return;
        if (DialogRules.Identify(Key(__0), Key(__1), null, "main_menu_ui/GENERIC_POPUP.ok") == DialogKind.Timeout)
            __result.SetMeta(TimeoutMarker, true);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(NGenericPopup), nameof(NGenericPopup.WaitForConfirmation))]
    private static void AfterInit(NGenericPopup __instance, LocString __0, LocString __1, LocString? __2, LocString __3)
    {
        if (__1 == null || __0 == null || __3 == null) return;
        var kind = DialogRules.Identify(Key(__1), Key(__0), __2 == null ? null : Key(__2), Key(__3));
        if (kind != DialogKind.Unknown) Schedule(__instance, kind);
    }

    // These screens initialize their own NVerticalPopup during _Ready.
    [HarmonyPostfix, HarmonyPatch(typeof(NModalContainer), nameof(NModalContainer.Add))]
    private static void Added(Node __0)
    {
        var kind = __0 switch
        {
            NMultiplayerWarningPopup => DialogKind.FirstRun,
            NAcceptTutorialsFtue => DialogKind.Tutorial,
            NAbandonRunConfirmPopup => DialogKind.Abandon,
            NDisconnectConfirmPopup => DialogKind.Disconnect,
            NErrorPopup error when error.HasMeta(TimeoutMarker) => DialogKind.Timeout,
            NErrorPopup => DialogKind.Error,
            NSettingsScreenPopup => DialogKind.Reset,
            NConfirmModLoadingPopup => DialogKind.Mods,
            _ => DialogKind.Unknown
        };
        if (kind != DialogKind.Unknown && __0 is Control popup) Schedule(popup, kind);
    }

    private static void Schedule(Control popup, DialogKind kind)
    {
        if (!UiScope.IsGameType(popup.GetType())) return;
        if (popup.IsNodeReady()) Bind(popup, kind);
        else Callable.From(() => Bind(popup, kind)).CallDeferred();
    }

    private static void Bind(Control popup, DialogKind kind)
    {
        DialogView? view = null;
        try
        {
            if (!GodotObject.IsInstanceValid(popup) || !popup.IsInsideTree() || !popup.IsNodeReady() ||
                popup.IsQueuedForDeletion() || popup.GetParent() is not NModalContainer host ||
                !ReferenceEquals(host.OpenModal, popup) || popup.HasNode(DialogView.CanvasName)) return;
            var language = LocManager.Instance?.Language;
            if (language is not ("zhs" or "eng")) return;
            view = new DialogView(popup, host, language == "zhs", kind);
            view.Attach();
        }
        catch (Exception error)
        {
            view?.Dispose();
            GD.PushWarning($"[Endfield-UI] Original {kind} dialog retained: {error.GetType().Name}");
        }
    }
}
