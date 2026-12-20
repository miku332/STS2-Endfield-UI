using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Modding;

namespace SpireSelect;

[ModInitializer(nameof(Init))]
public static class Entry
{
    public static void Init()
    {
        ThemePreference.Load();
        var harmony = new Harmony("sts2.endfield-ui");
        try
        {
            harmony.PatchAll(typeof(Entry).Assembly);
            GD.Print("[Endfield-UI] Loaded");
        }
        catch (Exception e)
        {
            harmony.UnpatchAll(harmony.Id);
            GD.PushWarning($"[Endfield-UI] Original UI retained: {e.GetType().Name}");
        }
    }
}
