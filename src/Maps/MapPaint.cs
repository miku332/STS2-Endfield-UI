using Godot;
using static SpireSelect.UiTheme;

namespace SpireSelect.Maps;

internal static class MapPaint
{
    public static void PaperLayer(Control c, string act, string title, string english, float scale)
    {
        var size = c.Size;
        c.DrawRect(new(Vector2.Zero, size), PageBase);
        for (int x = 0; x < size.X; x += 32) c.DrawLine(new(x, 0), new(x, size.Y), PageGrid);
        for (int y = 84; y < size.Y; y += 32) c.DrawLine(new(0, y), new(size.X, y), PageGrid);
        if (title.Length == 0) return;

        c.DrawSetTransform(Vector2.Zero, 0, Vector2.One * scale);
        for (int i = 0; i < 3; i++)
        {
            int x = 55 + i * 15;
            c.DrawColoredPolygon([new(x, 226), new(x+8, 208), new(x+17, 208), new(x+9, 226)], PageText);
        }
        c.Text(act, 116, 217, 114, 21, Shared.Label, PageText);
        c.Text(title, 55, 286, 176, english.Length > 0 ? 88 : 58, Shared.Bold, PageText);
        if (english.Length > 0) c.Text(english, 58, 362, 173, 17, Shared.Label, PageText);
    }

    public static void Legend(Control c, string title, bool zh)
    {
        c.Text(title, 0, 19, 166, 35, Shared.Bold, PageText);
        if (zh) c.Text("// LEGEND", 86, 25, 154, 14, Shared.Label, PageMuted);
        c.DrawRect(new(0, 54, 244, 4), PageText);
    }

    public static void Row(Control c, string text, bool focused)
    {
        if (focused) c.Cut(new(0, 5, c.Size.X, c.Size.Y - 10), Yellow);
        c.Text(text, 80, c.Size.Y / 2, c.Size.X - 90, 22, Shared.Bold, focused ? Ink : PageText);
        c.DrawLine(new(0, c.Size.Y - 1), new(c.Size.X, c.Size.Y - 1), PageRule);
    }

    public static void Action(Control c, Texture2D image, string? label, bool active)
    {
        var color = active ? Ink : PageText;
        c.Cut(new(Vector2.Zero, c.Size), active ? Yellow : PageTile);
        if (label == null)
            c.DrawTextureRect(image, new(c.Size / 2 - new Vector2(23, 23), new(46, 46)), false, color);
        else
        {
            c.DrawTextureRect(image, new(28, c.Size.Y / 2 - 15, 30, 30), false, color);
            c.Text(label, 71, c.Size.Y / 2, c.Size.X - 86, 21, Shared.Bold, color);
        }
    }
}
