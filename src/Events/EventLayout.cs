using Godot;
using SpireSelect.TopBar;

namespace SpireSelect.Events;

internal readonly record struct EventLayout(float Seam, float ArtScale, Vector2 ArtOrigin, Vector2 Column, float Scale)
{
    public const float Width = 766, Cut = 149, Gap = 14, Row = 102;

    // The stock portrait and its attached effects share a 2560 x 1200 reference frame.
    // The subject is in the left third. Keep it centered in the exposed part of that frame.
    public static EventLayout Fit(Vector2 screen, Vector2 portrait, Vector2 content)
    {
        float height = screen.Y - BarLayout.Height;
        float seam = Math.Min(screen.X - Width - 100, 967 + (screen.X - 1920) * .65f);
        float artScale = Math.Max((height + 48) / portrait.Y, (seam + 48) / (portrait.X * .62f));
        var art = new Vector2(Math.Min(-24, seam * .52f - portrait.X * .315f * artScale),
            BarLayout.Height + (height - portrait.Y * artScale) / 2);
        float scale = Math.Min(1, Math.Min(Width / Math.Max(1, content.X), (height - 84) / Math.Max(1, content.Y)));
        var origin = new Vector2(seam + (screen.X - seam - content.X * scale) / 2 - 6.5f,
            BarLayout.Height + (height - content.Y * scale) / 2 - 4);
        return new(seam, artScale, art, origin, scale);
    }

    // Reserve the whole row for stacked text when even a 22 px title will not fit.
    public static float Divider(float measured, float atMinimum) =>
        atMinimum > 234 ? 0 : Math.Clamp(MathF.Ceiling(measured) + 94, 196, 328);
}
