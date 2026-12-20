using Godot;

namespace SpireSelect.Maps;

internal readonly record struct MapLayout(float Scale, float LegendInset, float LegendY, Vector2 Tools, Vector2 Share)
{
    // The native opening animation slides MapLegend to 80% of the screen width.
    public static MapLayout Fit(float width, float height)
    {
        float scale = Math.Min(1, Math.Min(width / 1920, height / 1080));
        // Keep the legend clear of the rolled edge of the Underdocks parchment.
        float column = width - 276 * scale;
        float inset = column - .8f * width;
        float y = Math.Max(180 * scale, (height - 1080 * scale) / 2 + 218 * scale);
        return new(scale, inset, y, new(column, y + 504 * scale),
            new(width - 204 * scale, height - 114 * scale));
    }

    // The normal view stays fixed while the map scrolls. A share captures all three sections.
    public static Rect2 PaperBounds(Vector2 scroll, Vector2 screen, bool sharing, Rect2 parchment) =>
        sharing ? parchment : new Rect2(-scroll, screen);
}
