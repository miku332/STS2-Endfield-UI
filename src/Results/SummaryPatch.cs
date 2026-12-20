using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.Screens.GameOverScreen;
using MegaCrit.Sts2.Core.Runs;

namespace SpireSelect.Results;

// The first page has already released its banner and button by this point.
[HarmonyPatch(typeof(NGameOverScreen), "OpenSummaryScreen")]
internal static class SummaryPatch
{
    [HarmonyPostfix]
    private static void Opened(NGameOverScreen __instance)
    {
        var undo = new Restore();
        try
        {
            var language = LocManager.Instance?.Language;
            var type = typeof(NGameOverScreen);
            if (language is not ("zhs" or "eng") || __instance.GetType() != type ||
                AccessTools.Field(type, "_history")?.GetValue(__instance) is not RunHistory history ||
                AccessTools.Field(type, "_score")?.GetValue(__instance) is not int score) return;
            new ResultView(undo, language == "zhs", history.Win).AttachSummary(__instance, score);
        }
        catch (Exception error)
        {
            undo.Dispose();
            GD.PushWarning($"[Endfield-UI] Original run summary retained: {error.GetType().Name}");
        }
    }
}
