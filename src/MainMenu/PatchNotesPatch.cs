using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;

namespace SpireSelect.MainMenu;

[HarmonyPatch]
internal static class PatchNotesPatch
{
    private static readonly Dictionary<NPatchNotesScreen, PatchNotesView> Views = new();
    private static readonly System.Reflection.FieldInfo? Contents = AccessTools.Field(typeof(NPatchNotesScreen), "_screenContents");

    [HarmonyPrepare]
    private static bool Supported() => Contents?.FieldType == typeof(NScrollableContainer) &&
        AccessTools.DeclaredMethod(typeof(NPatchNotesScreen), "LoadPatchNoteText", [typeof(string)]) != null &&
        AccessTools.DeclaredMethod(typeof(NPatchNotesScreen), "PreviousPatchNote", Type.EmptyTypes) != null;

    // The game replaces its entire scroll container on each page turn, but reuses it on reopen.
    [HarmonyPostfix, HarmonyPatch(typeof(NPatchNotesScreen), "LoadPatchNoteText")]
    private static void Loaded(NPatchNotesScreen __instance, string __0)
    {
        if (!UiScope.IsGameType(__instance.GetType())) return;
        var screen = __instance;
        try
        {
            if (Views.Remove(screen, out var old)) old.Dispose();
            var language = LocManager.Instance?.Language;
            if (language is not ("zhs" or "eng") || !screen.IsOpen ||
                Contents?.GetValue(screen) is not NScrollableContainer scroll ||
                !PatchNotesLayout.TryDate(__0, out var date)) return;
            var view = new PatchNotesView(screen, scroll, date, language == "zhs", () => Close(screen));
            Views.Add(screen, view);
            view.Attach();
        }
        catch (Exception e)
        {
            Close(screen);
            GD.PushWarning($"[Endfield-UI] Original patch notes retained: {e.GetType().Name}");
        }
    }

    // The native left shortcut still calls PreviousPatchNote when the oldest issue hides its button.
    [HarmonyPrefix, HarmonyPatch(typeof(NPatchNotesScreen), "PreviousPatchNote")]
    private static bool Previous(NPatchNotesScreen __instance) =>
        !Views.TryGetValue(__instance, out var view) || view.HasPrevious;

    private static void Close(NPatchNotesScreen screen)
    {
        if (Views.Remove(screen, out var view)) view.Dispose();
    }
}
