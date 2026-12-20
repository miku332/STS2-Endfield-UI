using Godot;
using static SpireSelect.UiTheme;

namespace SpireSelect.TopBar;

internal static class BarPaint
{
    private static readonly Color Line = new("ffffff38"), Slot = new("ffffff10"), Life = new("f65c57");

    public static void Background(Control c)
    {
        c.DrawRect(new(0, 0, c.Size.X, BarLayout.Height), new Color(Bar, .94f));
        c.DrawLine(new(0, 83), new(c.Size.X, 83), Line);
    }

    public static void Identity(Control c, string name, string english, bool zh)
    {
        c.Cut(new(0, 5, 66, 62), Slot, 10);
        for (int i = 0; i < 14; i++)
        {
            float x = i * 7 - 28;
            c.DrawLine(new(Math.Max(0, x), 64 + Math.Min(0, x) * 2),
                new(Math.Min(65, x + 28), 8 + Math.Max(0, x + 28 - 65) * 2), Slot, 2, true);
        }
        if (zh) c.Text(english, 78, 21, 115, 12, Shared.Label, new Color("b9bcbb"));
        c.Text(name, 78, zh ? 45 : 35, 116, 23, zh ? Shared.Bold : Shared.Number, Paper);
    }

    public static void Divider(Control c) => c.DrawLine(new(-12, 19), new(-12, 61), Line);

    public static void Health(Control c, string value, Rect2 label)
    {
        Divider(c);
        float x = label.Position.X, w = label.Size.X;
        float fraction = BarLayout.HealthFraction(value);
        if (fraction < 0)
        {
            c.Text(value, x, 40, w, 30, Shared.Number, Paper);
            return;
        }
        int slash = value.IndexOf('/');
        c.Text(value[..slash], x, 34, w * .42f, 32, Shared.Number, Paper);
        c.Text("/", x + w * .43f, 37, w * .12f, 23, Shared.Digit, Rule);
        c.Text(value[(slash + 1)..], x + w * .59f, 37, w * .41f, 23, Shared.Number, new Color("c5c6c6"));
        for (int i = 0; i < 10; i++)
        {
            float start = x + i * w / 10, length = w / 10 - 2;
            c.DrawRect(new(start, 57, length, 5), Line);
            float fill = Math.Clamp(fraction * 10 - i, 0, 1);
            if (fill > 0) c.DrawRect(new(start, 57, length * fill, 5), Life);
        }
    }

    public static void Potion(Control c, Rect2 holder) =>
        c.Cut(new(holder.GetCenter() - new Vector2(28, 28), new Vector2(56, 56)), Slot);

    public static void Route(Control c)
    {
        for (int i = 0; i < 4; i++)
        {
            float x = -22 + i * 4;
            c.DrawLine(new(x, 48), new(x + 7, 32), Line, 2, true);
        }
    }

    public static void Action(Control c, Texture2D icon, string caption, string? count, ButtonState state)
    {
        float width = c.Size.X - 8, y = c.Size.Y / 2 + (state.Pressed ? 2 : 0);
        var box = new Rect2(4, y - 28, width, 56);
        c.Cut(box, Slot, 10);
        float progress = width * state.Sweep;
        if (progress > 0)
        {
            var highlight = new Rect2(box.Position, new Vector2(progress, 56));
            if (progress > width - 10) c.Cut(highlight, Yellow, progress - width + 10);
            else c.DrawRect(highlight, Yellow);
        }
        var text = state.Sweep >= .5f ? Ink : Paper;
        if (state.Sweep > .5f) c.DrawColoredPolygon([new(12, y - 6), new(19, y), new(12, y + 6)], Ink);
        c.DrawTextureRect(icon, new(24, y - 20, 40, 40), false);
        float edge = width - (count == null ? 6 : 54);
        c.Text(caption, 70, y, edge - 74, 20, Shared.Bold, text, HorizontalAlignment.Center);
        if (count == null) return;
        c.DrawLine(new(edge, y - 12), new(edge, y + 12), new Color(text, .32f));
        c.Text(count, edge + 6, y, 44, 24, Shared.Number, text, HorizontalAlignment.Center);
    }
}
