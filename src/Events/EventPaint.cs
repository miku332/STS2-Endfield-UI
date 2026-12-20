using Godot;
using static SpireSelect.UiTheme;
using static SpireSelect.Events.EventLayout;

namespace SpireSelect.Events;

internal static class EventPaint
{
    public static void PaperLayer(Control c, float seam)
    {
        const int bleed = 120;
        float right = c.Size.X + bleed, lower = c.Size.Y + bleed, corner = c.Size.Y - Cut;
        c.DrawColoredPolygon([new(seam, -bleed), new(right, -bleed), new(right, lower),
            new(seam - Cut - bleed, lower), new(seam, corner)], Sheet);
        var grid = new Color("52625b0b");
        for (float x = seam + 25; x < right; x += 32)
            c.DrawLine(new(x, -bleed), new(x, lower), grid);
        for (float y = -108; y < lower; y += 32)
            c.DrawLine(new(seam, y), new(right, y), grid);
        for (int i = 0; i < 15; i++)
        {
            var start = new Vector2(seam + 1 - i * 8, corner + 30 + i * 8);
            c.DrawLine(start, start + new Vector2(6, 11), Ink, 4, true);
        }
    }

    public static void Heading(Control c, string subtitle, string title)
    {
        for (int i = 0; i < 3; i++)
        {
            float x = i * 16;
            c.DrawColoredPolygon([new(x, 28), new(x + 8, 10), new(x + 17, 10), new(x + 9, 28)], Ink);
        }
        c.Text(subtitle, 64, 19, Width - 136, 19, Shared.Label);
        float line = Math.Min(Width - 48, Shared.Label.GetStringSize(subtitle, fontSize: 19).X + 88);
        c.DrawLine(new(line, 19), new(Width, 19), Rule);
        c.Text(title, 0, 94, Width, 84, Shared.Bold);
    }
}
