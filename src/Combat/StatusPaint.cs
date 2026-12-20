using Godot;
using static SpireSelect.UiTheme;

namespace SpireSelect.Combat;

internal static class StatusPaint
{
    private static readonly Color Red = new("ff5149"), Blue = new("71ceff"),
        Damage = new("ff9a45"), Poison = new("8bd354"), Doom = new("bc81f6");

    public static void Track(Control bar, HealthBands bands, bool guarded, bool infinite, float? displayWidth = null)
    {
        var layout = new HealthLayout(displayWidth ?? bar.Size.X, bar.Size.Y);
        const float left = 5, skew = 2;
        float width = layout.Width - left * 2;
        if (width <= 0) return;
        void Band(float end, Color color)
        {
            if (end <= 0) return;
            float right = left + end * width;
            bar.DrawColoredPolygon([new(left + skew, layout.Top), new(right + skew, layout.Top),
                new(right - skew, layout.Bottom), new(left - skew, layout.Bottom)], color);
        }
        bar.DrawRect(new(left - skew - 1, layout.Top - 2, width + 2 * skew + 2,
            layout.Bottom - layout.Top + 4), new Color(Ink, .8f));
        Band(1, new Color(Colors.White, .22f));
        Band(bands.Damage, Damage);
        Band(bands.Poison, Poison);
        Band(bands.Health, infinite ? new Color("c5bbed") : guarded ? Blue : Red);
        Band(bands.Doom, Doom);
    }

    public static void Reading(Control layer, Vector2 origin, Vector2 size, string text, Color color)
    {
        var layout = new HealthLayout(size.X, size.Y);
        if (layout.TextWidth <= 0 || string.IsNullOrEmpty(text)) return;
        int slash = text.IndexOf('/');
        bool numeric = slash > 0 && int.TryParse(text.AsSpan(0, slash), out _) && int.TryParse(text.AsSpan(slash + 1), out _);
        Number(layer, text, origin.X + layout.CenterX, origin.Y + layout.CenterY, layout.TextWidth,
            numeric ? 22 : 18, color, numeric ? Shared.Number : Shared.Bold);
    }

    public static void Number(Control layer, string text, float x, float y, float width, int size, Color color, Font font)
    {
        if (string.IsNullOrEmpty(text)) return;
        while (size > 10 && font.GetStringSize(text, fontSize: size).X > width) size--;
        // Keep all digits for unusually high modded counts even at the minimum font size.
        float measured = font.GetStringSize(text, fontSize: size).X;
        if (measured > width)
        {
            layer.DrawSetTransform(new(x, y), 0, new(width / measured, 1));
            width = measured;
            x = y = 0;
        }
        var baseline = new Vector2(x - width / 2, y + (font.GetAscent(size) - font.GetDescent(size)) / 2);
        layer.DrawStringOutline(font, baseline, text, HorizontalAlignment.Center, width, size, 4, new Color(Ink, .92f));
        layer.DrawString(font, baseline, text, HorizontalAlignment.Center, width, size, color);
    }
}
