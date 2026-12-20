using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Events;

namespace SpireSelect.Events;

[HarmonyPatch(typeof(NEventLayout))]
internal static class EventPatch
{
    private static readonly ConditionalWeakTable<NEventLayout, EventView> Views = new();

    [HarmonyPostfix, HarmonyPatch(nameof(NEventLayout.SetEvent))]
    private static void AfterSetEvent(NEventLayout __instance, EventModel __0)
    {
        try
        {
            if (__instance.GetType() != typeof(NEventLayout) || __0.LayoutType != EventLayoutType.Default ||
                __0.GetType().Assembly != typeof(EventModel).Assembly || Views.TryGetValue(__instance, out _)) return;
            var language = LocManager.Instance?.Language;
            if (language is not ("zhs" or "eng")) return;
            var view = new EventView(__instance, Subtitle(__0, language == "zhs"));
            Views.Add(__instance, view);
            view.Attach();
            GD.Print("[Endfield-UI] Event UI attached");
        }
        catch (Exception error) { Release(__instance, error); }
    }

    // The English fallback is already loaded. Never switch the active game language.
    private static string Subtitle(EventModel model, bool chinese)
    {
        if (!chinese) return "EVENT";
        var key = model.Title;
        var table = LocManager.Instance.GetTable(key.LocTable);
        if (AccessTools.Field(typeof(LocTable), "_fallback")?.GetValue(table) is LocTable english &&
            english.HasEntry(key.LocEntryKey))
        {
            string text = english.GetRawText(key.LocEntryKey);
            if (text.Length > 0 && !text.Contains('{') && !text.Contains('[')) return text.ToUpperInvariant();
        }
        return "EVENT";
    }

    // Every page (including Proceed) replaces its controls after formatting the description.
    [HarmonyPostfix, HarmonyPatch(nameof(NEventLayout.AddOptions))]
    private static void AfterAddOptions(NEventLayout __instance)
    {
        if (!Views.TryGetValue(__instance, out var view)) return;
        try { view.RefreshPage(); }
        catch (Exception error) { Release(__instance, error); }
    }

    internal static void Release(NEventLayout screen, Exception? error = null)
    {
        if (Views.TryGetValue(screen, out var view) && Views.Remove(screen)) view.Dispose();
        if (error != null) GD.PushWarning($"[Endfield-UI] Original event UI retained: {error.GetType().Name}");
    }
}
