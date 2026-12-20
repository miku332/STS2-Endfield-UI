using Godot;
using SpireSelect.MainMenu;

namespace SpireSelect.Settings;

internal readonly record struct ChoiceFrame(Vector2 Size, Vector2 Pointer, bool Directional, ulong Focus, string? Value);

internal readonly struct SettingsLayout(float width, float height, bool inRun)
{
    public MenuLayout Page { get; } = new(width, height);
    public float Left => (Page.Width - 1920) / 2;
    public const int MaxTabs = 10;
    public Rect2 Tab(int index, int count)
    {
        if (count is < 4 or > MaxTabs || index < 0 || index >= count)
            throw new ArgumentOutOfRangeException(nameof(count));
        // The pause stack keeps its back button on the left, beneath the tabs.
        int height = Math.Min(104, (inRun ? 520 : 640) / count);
        return new(Left + 64, 170 + height * index, 424, height);
    }
    public float ArtTop(int count) => Tab(count - 1, count).End.Y + 14;
    public Rect2 List => new(Left + 644, 228, 1152, Page.BarTop - 278);
    public Rect2 Scrollbar => new(Left + 1813, 228, 48, List.Size.Y);
    public Rect2 Back => new(Left + 82, Page.BarTop + 17, 162, 70);
    public Rect2 Volume => new(Left + 1064, Page.BarTop + 20, 322, 64);
    public Rect2 Reset => new(Left + 1600, Page.BarTop + 17, 238, 70);
    public const float BottomPadding = 30;
    public static float ScrollY(float requested, float height, float viewport) =>
        height <= viewport ? 0 : Math.Clamp(requested, viewport - height - BottomPadding, 0);

    // A row can be partially visible even after the list's origin has scrolled off screen.
    public static Rect2 RowBounds(Rect2 row, Vector2 contentOrigin) => new(row.Position + contentOrigin, row.Size);
    public static bool InView(Rect2 row, float viewport) => row.End.Y > 0 && row.Position.Y < viewport;

    public static float Fraction(float x, float width) => Math.Clamp(x / width, 0, 1);
    public static float Thumb(float viewport, float content) =>
        Math.Clamp(viewport / Math.Max(viewport, content), .08f, 1);

    public const float TrainInset = 9;
    public static float TrainRatio(float y, float grip, float height) =>
        DarkScrollbar.Progress(y - TrainInset, height - 2 * TrainInset - grip);

    // Fit the live popup and its hit areas together, including the game's own scrollbar.
    public static float PopupScale(float height, float remaining) =>
        height <= 0 ? 1 : Math.Clamp(remaining / height, .1f, 1);
}
