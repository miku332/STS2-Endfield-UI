using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace SpireSelect.RestSites;

[HarmonyPatch(typeof(NRestSiteRoom), nameof(NRestSiteRoom._Ready))]
internal static class RestPatch
{
    private static void Postfix(NRestSiteRoom __instance)
    {
        var undo = new Restore();
        try
        {
            var lang = LocManager.Instance?.Language;
            if (lang is not ("zhs" or "eng") || __instance.GetType() != typeof(NRestSiteRoom)) return;
            var me = LocalContext.GetMe(__instance.Characters.Select(c => c.Player));
            if (me == null) return;
            new RestView(__instance, me, lang == "zhs", undo).Attach();
            GD.Print("[Endfield-UI] Rest site UI attached");
        }
        catch (Exception error) { RestoreRoom(undo, error); }
    }

    public static void RestoreRoom(Restore undo, Exception error)
    {
        undo.Dispose();
        GD.PushWarning($"[Endfield-UI] Original rest site UI retained: {error.GetType().Name}");
    }

    public static string Subtitle(RestSiteOption option)
    {
        var key = option.Title;
        var table = LocManager.Instance.GetTable(key.LocTable);
        return AccessTools.Field(typeof(LocTable), "_fallback")?.GetValue(table) is LocTable english &&
            english.HasEntry(key.LocEntryKey) ? english.GetRawText(key.LocEntryKey).ToUpperInvariant() : option.OptionId;
    }

    // Only the local Mend command sets this flag. Potion targeting uses the same manager.
    private static readonly System.Reflection.FieldInfo? Executing = AccessTools.Field(typeof(NRestSiteButton), "_executingOption");
    public static bool IsMending(NRestSiteButton button) => Executing?.GetValue(button) is true;
}
