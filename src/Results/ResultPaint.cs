using Godot;
using static SpireSelect.UiTheme;

namespace SpireSelect.Results;

internal static class ResultPaint
{
    public const float HeaderScale = .8f;
    public static readonly Vector2 ButtonArt = new(260, 94);
    public static readonly Vector2 ButtonSize = new(228, 82);
    public static float TitleY(float height, bool won) => height / 2 - (won ? 294 : 278);

    public static Rect2 Body(Vector2 size) =>
        new(new Vector2(Math.Max(60, (size.X - 1000) / 2), size.Y / 2 - 186),
            new Vector2(Math.Min(size.X - 120, 1000), 386));

    public static string Message(string text) => text
        .Replace("[green]", "[color=#98efad][b]").Replace("[/green]", "[/b][/color]")
        .Replace("[gold]", "[color=#edc375]").Replace("[/gold]", "[/color]")
        .Replace("[blue]", "[color=#87cfff]").Replace("[/blue]", "[/color]");

    public static void Header(Control c, string title, bool zh, bool won)
    {
        float x = c.Size.X / 2, y = TitleY(c.Size.Y, won);
        c.DrawSetTransform(new Vector2(x, y) * (1 - HeaderScale), 0, Vector2.One * HeaderScale);
        if (zh)
        {
            string caption = won ? "VICTORY" : "DEFEAT";
            float w = Shared.Wordmark.GetStringSize(caption, fontSize: 29).X;
            c.Text(caption, x - w / 2, y - 112, w + 2, 29, Shared.Wordmark, Paper);
            foreach (int sign in new[] { -1, 1 })
            {
                var start = new Vector2(x + sign * (w / 2 + 18), y - 112);
                c.DrawLine(start, start + Vector2.Right * (sign * 38), Paper, 4);
            }
        }

        var font = zh ? Shared.Bold : Shared.Label;
        int size = zh ? (won ? 138 : 146) : 108;
        string suffix = zh && won && title.EndsWith("……？", StringComparison.Ordinal) ? "……？" : "";
        string main = title[..(title.Length - suffix.Length)];
        float max = Math.Min(810, c.Size.X - 600);
        float Width() => font.GetStringSize(main, fontSize: size).X;
        float Tail() => suffix.Length == 0 ? 0 : font.GetStringSize(suffix, fontSize: size * 56 / 100).X;
        while (size > 38 && Width() + Tail() > max) size--;
        float width = Width(), tail = Tail(), half = (width + tail) / 2;
        c.Text(main, x - half, y, width + 2, size, font, Paper);
        if (tail > 0) c.Text(suffix, x - half + width, y + 23, tail + 2, size * 56 / 100, font, Paper);
        foreach (int sign in new[] { -1, 1 })
        {
            float start = x + sign * (half + 42);
            for (int i = 0; i < 6; i++)
            {
                float at = start + sign * (8 + i * 11);
                c.DrawLine(new(at - 7, y + 11), new(at + 7, y - 11), Paper, 5, true);
            }
            c.DrawLine(new(start + sign * 82, y), new(start + sign * (won ? 194 : 238), y),
                new Color(Paper, .5f));
        }
        c.DrawSetTransform(Vector2.Zero);
    }

    public static void Continue(Control c, string title, bool zh, string caption = "CONTINUE")
    {
        c.DrawSetTransform(Vector2.Zero, 0, c.Size / ButtonArt);
        float length = Math.Min(642, c.GetViewportRect().Size.X / 2 - 226);
        var rule = new Color(Paper, .32f);
        c.DrawLine(new(-24 - length, 47), new(-24, 47), rule);
        c.DrawLine(new(284, 47), new(284 + length, 47), rule);
        c.Cut(new Rect2(Vector2.Zero, ButtonArt), Yellow, 21);
        if (zh) c.Text(caption, 30, 25, 145, 14, Shared.Label, Ink);
        c.Text(title, 30, zh ? 58 : 47, 140, zh ? 34 : 24, zh ? Shared.Bold : Shared.Label, Ink);
        for (int i = 0; i < 4; i++)
            c.DrawLine(new(176 + i * 12, 63), new(196 + i * 12, 31), Ink, 5, true);
        c.DrawSetTransform(Vector2.Zero);
    }
}
