using Godot;
using static SpireSelect.UiTheme;

namespace SpireSelect;

internal static class OptionDrawing
{
    public static void Tick(this Control c, Vector2 center, bool value, bool enabled)
    {
        var box = new Rect2(center - new Vector2(16, 16), new(32, 32));
        c.DrawRect(box, !enabled ? Chip : value ? Yellow : Paper);
        c.DrawRect(box, enabled ? Ink : Rule, false, 2);
        if (value) c.Check(center, enabled ? Ink : Muted);
    }

    // Godot only accepts a stroke width for unfilled rectangles.
    public static void CheckBoxFrame(this Control c, Rect2 box, Color color, bool selected, float stroke = 2)
    {
        if (selected) c.DrawRect(box, color);
        else c.DrawRect(box, color, false, stroke);
    }

    public static void Check(this Control c, Vector2 center, Color color) =>
        c.DrawPolyline([center + new Vector2(-10, 0), center + new Vector2(-3, 7),
            center + new Vector2(10, -7)], color, 4, true);

    public static void Slider(this Control c, Rect2 box, float ratio, bool dark, bool hot)
    {
        var y = box.GetCenter().Y;
        var x = box.Position.X + Math.Clamp(ratio, 0, 1) * box.Size.X;
        c.DrawLine(new(box.Position.X, y), new(box.End.X, y), dark ? Muted : Rule, 6);
        c.DrawLine(new(box.Position.X, y), new(x, y), dark ? Yellow : Ink, 6);
        var grip = new Rect2(x - 7, y - 14, 14, 28);
        if (hot) c.DrawRect(grip.Grow(4), dark ? Paper : Ink);
        c.DrawRect(grip, hot ? Yellow : dark ? Paper : Ink);
    }

    public static void Arrow(this Control c, Vector2 center, int direction, bool enabled, bool hot)
    {
        c.DrawRect(new(center - new Vector2(20, 20), new(40, 40)), hot && enabled ? Yellow : Chip);
        c.DrawPolyline([center + new Vector2(-3 * direction, -7), center + new Vector2(4 * direction, 0),
            center + new Vector2(-3 * direction, 7)], enabled ? Ink : Rule, 3, true);
    }

    public static void Choice(this Control c, Rect2 r, string text, bool enabled, bool open)
    {
        c.Cut(r, enabled ? Bar : Chip, open ? 0 : 11);
        float y = r.GetCenter().Y;
        c.Text(text, r.Position.X + 23, y, r.Size.X - 82, 24, Shared.Bold, enabled ? Paper : Muted);
        float x = r.End.X - 34;
        if (enabled)
        {
            int d = open ? -4 : 4;
            c.DrawPolyline([new(x - 8, y - d), new(x, y + d), new(x + 8, y - d)], Paper, 3, true);
        }
        else
        {
            for (int i = 0; i < 6; i++)
                c.DrawLine(new(x - 24 + i * 6, y + 24), new(x + i * 6, y - 24), Rule, 1, true);
        }
    }

    public static Rect2 ScrollThumb(Rect2 bounds, float ratio, float fraction)
    {
        var h = bounds.Size.Y * fraction;
        var y = bounds.Position.Y + (bounds.Size.Y - h) * Math.Clamp(ratio, 0, 1);
        return new(bounds.GetCenter().X - 4, y, 9, h);
    }

    public static void ScrollTrack(this Control c, Rect2 bounds, float ratio, float fraction,
        bool dark = false, bool hot = false)
    {
        var thumb = ScrollThumb(bounds, ratio, fraction);
        var x = bounds.GetCenter().X;
        c.DrawRect(new(x - 1, bounds.Position.Y, 3, bounds.Size.Y), dark ? new Color(Colors.White, .27f) : Rule);
        c.DrawRect(thumb, hot ? Yellow : dark ? Paper : Ink);
        for (int i = -1; i <= 1; i++)
            c.DrawRect(new(x - 2, thumb.GetCenter().Y + 4 * i, 5, 1), dark ? Ink : Paper);
    }
}
