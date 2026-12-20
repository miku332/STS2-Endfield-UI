using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;

namespace SpireSelect.Modes;

// 0.115.0 rebuilds the host's run without IsCustomGame. Keep the hint only for
// the lifetime of that exact result. Neither the save nor the network data changes.
[HarmonyPatch(typeof(RunManager), nameof(RunManager.CanonicalizeSave))]
internal static class CustomLoadHint
{
    private static readonly ConditionalWeakTable<SerializableRun, object> custom = new();

    [HarmonyPostfix]
    public static void Remember(SerializableRun __0, SerializableRun? __result)
    {
        if (__result != null && __0 is { IsCustomGame: true }) custom.GetOrCreateValue(__result);
    }

    public static bool Matches(SerializableRun run, IEnumerable<ModelId>? known = null)
    {
        return run.GameMode == GameMode.Standard && !run.DailyTime.HasValue && HasCustomRules(run, known);
    }

    public static bool HasCustomRules(SerializableRun run, IEnumerable<ModelId>? known = null)
    {
        if (run.IsCustomGame || custom.TryGetValue(run, out _)) return true;
        // A joining client gets a network copy. Only use modifiers from the
        // game's custom list as evidence, never arbitrary third-party metadata.
        if (run.Modifiers.Count == 0) return false;
        known ??= ModelDb.GoodModifiers.Concat(ModelDb.BadModifiers).Select(m => m.Id);
        return known.Any(id => run.Modifiers.Any(m => m.Id == id));
    }
}
