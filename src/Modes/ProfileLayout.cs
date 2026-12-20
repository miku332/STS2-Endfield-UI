using System.Globalization;
using Godot;

namespace SpireSelect.Modes;

internal readonly record struct ProfileLayout(ModeLayout Menu)
{
    private const float Inset = 148, Gap = 30, Width = (1920 - 2 * Inset - 2 * Gap) / 3f;
    public Rect2 Card(int index, float highlight)
    {
        float lift = 14 * highlight;
        return new(Menu.Left + Inset + index * (Width + Gap), Menu.Page.Top + 350 - lift, Width, 436 + lift);
    }

    public Rect2 Delete(int index)
    {
        var card = Card(index, 0);
        return new(card.GetCenter().X - 88, card.End.Y + 22, 176, 54);
    }
}

// Only reformat the label already produced by the game. Unknown date formats stay intact.
internal readonly record struct ProfileInfo(string DurationLabel, string Duration, string UpdatedLabel,
    string Date, string Clock)
{
    public static ProfileInfo? Read(bool saved, string text, string format, CultureInfo culture)
    {
        if (!saved) return null;
        var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (lines.Length != 4) throw new InvalidOperationException("Unknown profile description");
        if (DateTime.TryParseExact(lines[3], format, culture, DateTimeStyles.AllowWhiteSpaces, out var time))
            return new(lines[0], lines[1], lines[2], time.ToString("yyyy.MM.dd", CultureInfo.InvariantCulture),
                time.ToString("HH:mm", CultureInfo.InvariantCulture));
        return new(lines[0], lines[1], lines[2], lines[3], "");
    }
}
