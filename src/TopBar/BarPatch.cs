using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Runs;

namespace SpireSelect.TopBar;

[HarmonyPatch(typeof(NGlobalUi), nameof(NGlobalUi.Initialize))]
internal static class BarPatch
{
    private static void Postfix(NGlobalUi __instance, RunState __0)
    {
        var restore = new Restore();
        try
        {
            var language = LocManager.Instance?.Language;
            if (language is not ("zhs" or "eng") || LocalContext.GetMe(__0) is not { } player) return;
            var ui = __instance;
            var character = player.Character;
            var view = new BarView(ui.TopBar, restore, language == "zhs", __0.GameMode == GameMode.Dread);
            view.Attach(character.Title.GetFormattedText(), character.Id.Entry.Replace('_', ' '));
            if (__0.GameMode == GameMode.Blitz) BlitzRoute.Attach(ui.TopBar.BlitzMap, restore);
            ui.TreeExiting += restore.Dispose;
            restore.Remember(ui, () => ui.TreeExiting -= restore.Dispose);
            GD.Print($"[Endfield-UI] Top bar attached ({__0.GameMode})");
        }
        catch (Exception e)
        {
            restore.Dispose();
            GD.PushWarning($"[Endfield-UI] Original top bar retained: {e.GetType().Name}");
        }
    }
}
