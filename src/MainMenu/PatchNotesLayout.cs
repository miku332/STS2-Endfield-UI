using System.Globalization;
using Godot;

namespace SpireSelect.MainMenu;

internal readonly struct PatchNotesLayout(float width, float height)
{
    public MenuLayout Page { get; } = new(width, height);
    public float Left => (Page.Width - 1920) / 2;
    public const float TextWidth = 1014;
    public Rect2 Reading => new(746, 75, 1110, Page.BarTop - 128);
    public Rect2 Track => new(1808, Reading.Position.Y, 48, Reading.Size.Y);
    public Rect2 Back => new(80, Page.BarTop + 18, 166, 68);
    // Keep both slots even at either end of the archive. No alignment based on visible count.
    public Rect2 Previous => new(1436, Page.BarTop + 18, 192, 68);
    public Rect2 Next => new(1648, Page.BarTop + 18, 192, 68);
    public Rect2 Target(Rect2 box) => new((box.Position + new Vector2(Left, 0)) * Page.Scale, box.Size);
    public float ScrollY(float requested, float height) => Math.Clamp(requested, Math.Min(0, Reading.Size.Y - height), 0);

    public static bool TryDate(string path, out DateTime date) => DateTime.TryParseExact(
        Path.GetFileNameWithoutExtension(path), "yyyy_MM_d", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
}
