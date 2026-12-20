using Godot;

namespace SpireSelect;

// A single local preference, independent of profiles, cloud saves and installed mod files.
internal static class ThemePreference
{
    public static bool IsLight { get; private set; }
    private static string FileName => Path.Combine(OS.GetUserDataDir(), "Endfield-UI.theme");

    public static void Load()
    {
        try { LoadFrom(PreferredPath(OS.GetUserDataDir())); }
        catch (Exception e) { GD.PushWarning($"[Endfield-UI] Cannot read theme, using dark: {e.GetType().Name}"); }
    }

    public static void Toggle(string? path = null)
    {
        IsLight = !IsLight;
        try { SaveTo(path ?? FileName); }
        catch (Exception e) { GD.PushWarning($"[Endfield-UI] Theme changed for this session only: {e.GetType().Name}"); }
    }

    // Read legacy preferences until the first change. Never overwrite the old file.
    internal static string PreferredPath(string directory)
    {
        var current = Path.Combine(directory, "Endfield-UI.theme");
        return File.Exists(current) ? current : Path.Combine(directory, "SpireSelect.theme");
    }

    internal static void LoadFrom(string path)
    {
        IsLight = false;
        if (File.Exists(path)) IsLight = File.ReadAllText(path).Trim() == "light";
    }

    private static void SaveTo(string path)
    {
        var temp = path + ".tmp";
        File.WriteAllText(temp, IsLight ? "light" : "dark");
        File.Move(temp, path, overwrite: true);
    }
}
