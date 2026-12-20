using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.Screens.GameOverScreen;
using MegaCrit.Sts2.Core.Nodes.Screens.DailyRun;
using SpireSelect.Modes;
using MegaCrit.Sts2.Core.Runs;

namespace SpireSelect.Results;

[HarmonyPatch(typeof(NGameOverScreen), nameof(NGameOverScreen._Ready))]
internal static class ResultPatch
{
    [HarmonyPostfix]
    private static void Ready(NGameOverScreen __instance)
    {
        var undo = new Restore();
        try
        {
            var language = LocManager.Instance?.Language;
            if (language is not ("zhs" or "eng") || __instance.GetType() != typeof(NGameOverScreen)) return;
            var type = typeof(NGameOverScreen);
            if (AccessTools.Field(type, "_history")?.GetValue(__instance) is not RunHistory history) return;
            var quote = history.Win ? null : AccessTools.Field(type, "_encounterQuote")?.GetValue(__instance) as string;
            bool zh = language == "zhs";
            new ResultView(undo, zh, history.Win).Attach(__instance, quote);
            if (history.GameMode == GameMode.Daily)
            {
                var ui = __instance.GetNode<Control>("%Ui");
                var board = __instance.GetNode<NDailyRunLeaderboard>("%DailyRunLeaderboard");
                var layer = DailyLeaderboardLayer.Attach(ui, board, zh);
            }
        }
        catch (Exception error)
        {
            undo.Dispose();
            GD.PushWarning($"[Endfield-UI] Original game over screen retained: {error.GetType().Name}");
        }
    }
}
