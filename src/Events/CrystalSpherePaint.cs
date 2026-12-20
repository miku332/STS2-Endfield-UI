using Godot;
using static SpireSelect.UiTheme;

namespace SpireSelect.Events;

internal static class CrystalSpherePaint
{
    public const int Width = 410, ToolHeight = 108, Gap = 14, GuideTop = 52;
    public static readonly Vector2 ProceedSize = new(250, 80);
    public static Vector2 ProceedPosition(Vector2 size) => size - ProceedSize - new Vector2(82, 80);

    // The board is a fixed-size child of the centred background. Keep the column to its right.
    public static Rect2 Column(Vector2 size)
    {
        float scale = Math.Clamp(Math.Min((size.X - 1120) / 800, size.Y / 1080), .75f, 1);
        // Reserve the board's half width, a small gap and the tool hotkey on compact hosts.
        scale = Math.Min(scale, Math.Min((size.X / 2 - 237) / 546, size.Y / 876));
        if (scale <= 0) throw new InvalidOperationException("No room for divination tools");
        return new(size.X - 492 * scale, size.Y / 2 - 236 * scale, Width * scale, 674 * scale);
    }

    public static Rect2 Segment(int index, int total)
    {
        float step = (Width + 8f) / total;
        return new(index * step, -46, step - 8, 6);
    }

    public static string Instructions(string raw) => raw.Replace("[gold]", "[b]").Replace("[/gold]", "[/b]")
        .Replace("[red]", "[b]").Replace("[/red]", "[/b]");

    private static void Stripes(Control c, float x, float y, int count, Color color)
    {
        for (int i = 0; i < count; i++, x += 9)
            c.DrawLine(new(x, y + 6), new(x + 7, y - 6), color, 4, true);
    }

    public static void Backdrop(Control c, Vector2 size, string title, bool zh)
    {
        float edge = Column(size).Position.X;
        void Shade(float x, float end, Color a, Color b) => c.DrawPolygon(
            [new(x, 0), new(end, 0), new(end, size.Y), new(x, size.Y)], [a, b, b, a]);
        Shade(edge - 236, edge, new Color("10101600"), new Color("101016ce"));
        Shade(edge, size.X, new Color("101016ce"), new Color("111114f7"));
        Stripes(c, 66, 68, 5, Paper);
        c.Text(zh ? "CRYSTAL SPHERE" : "EVENT", 126, 68, 340, 16, Shared.Label, Paper);
        c.Text(title, 64, 126, zh ? 280 : 410, zh ? 64 : 48, Shared.Bold, Paper);
    }

    public static void Count(Control c, int left, int total, bool zh)
    {
        if (zh) c.Text("DIVINATIONS LEFT", 0, -118, 290, 14, Shared.Label, new Color("c4c4ca"));
        c.Text(zh ? "剩余占卜次数" : "Divinations left", 0, zh ? -87 : -100, 290, 32, Shared.Bold, Paper);
        c.Text(left.ToString(), 294, -108, 116, 98, Shared.Number, Paper, HorizontalAlignment.Right);
        for (int i = 0; i < total; i++) c.DrawRect(Segment(i, total), i < left ? Paper : new Color("ffffff36"));
    }

    public static void Tool(Control c, Texture2D icon, string label, string caption, bool active, bool hot)
    {
        var bounds = new Rect2(Vector2.Zero, c.Size);
        c.Cut(bounds, active ? Yellow : new Color(hot ? "ffffff40" : "ffffff1f"), 16);
        var color = active ? Ink : Paper;
        c.DrawTextureRect(icon, new(26, 22, 64, 64), false);
        bool bilingual = caption.Length > 0;
        c.Text(label, 112, bilingual ? 42 : 54, 228, 32, Shared.Bold, color);
        if (bilingual) c.Text(caption, 112, 76, 228, 13, Shared.Label, new Color(color, .8f));
        if (active) c.DrawPolyline([new(355, 54), new(364, 63), new(383, 44)], Ink, 5, true);
        else if (hot) c.DrawRect(new(0, 0, 5, c.Size.Y), Paper);
    }

    public static void Guide(Control c, string title)
    {
        float end = Math.Min(330, Shared.Bold.GetStringSize(title, fontSize: 28).X + 16);
        c.Text(title, 0, GuideTop + 17, end - 16, 28, Shared.Bold, Paper);
        var line = new Color("ffffff54");
        c.DrawLine(new(end, GuideTop + 17), new(376, GuideTop + 17), line);
        Stripes(c, 376, GuideTop + 17, 4, new Color("ffffff99"));
    }

    public static void Proceed(Control c, string label, bool hot)
    {
        c.Cut(new(Vector2.Zero, c.Size), hot ? Yellow : Raised, 16);
        c.Text(label, 10, c.Size.Y / 2, c.Size.X - 20, 30, Shared.Bold, Ink, HorizontalAlignment.Center);
    }
}
