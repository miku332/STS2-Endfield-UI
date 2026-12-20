using Godot;
using System.Globalization;
using System.Text.RegularExpressions;
using static SpireSelect.UiTheme;
using static SpireSelect.Results.SummaryLayout;

namespace SpireSelect.Results;

internal static class SummaryPaint
{
    private static readonly Color Dim = new("c0c0bd"), Line = new(1, 1, 1, .21f);

    public static void Sheet(Control c, bool zh, bool won, string title, int score)
    {
        const int mid = Width / 2;
        if (zh)
        {
            c.Text(won ? "VICTORY" : "DEFEAT", mid - 125, CaptionY, 250, 19, Shared.Wordmark, Paper, HorizontalAlignment.Center);
            foreach (int side in new[] { -1, 1 })
                c.DrawLine(new(mid + side * 98, CaptionY), new(mid + side * 125, CaptionY), Paper, 3);
        }
        var face = zh ? Shared.Bold : Shared.Label;
        bool question = zh && won && title.EndsWith("……？", StringComparison.Ordinal);
        string name = question ? title[..^3] : title;
        float suffix = question ? face.GetStringSize("……？", fontSize: 46).X : 0;
        float width = Math.Min(650 - suffix, face.GetStringSize(name, fontSize: 74).X + 2);
        float half = (width + suffix) / 2;
        c.Text(name, mid - half, 128, width, 74, face, Paper, HorizontalAlignment.Center);
        if (question) c.Text("……？", mid - half + width, 142, suffix + 2, 46, face, Paper);
        foreach (int side in new[] { -1, 1 })
        {
            float x = mid + side * (half + 27);
            for (int i = 0; i < 5; i++)
            {
                float at = x + side * (6 + 8 * i);
                c.DrawLine(new(at - 5, 135), new(at + 5, 121), Paper, 3, true);
            }
            c.DrawLine(new(x + side * 54, 128), new(x + side * 178, 128), Line);
        }
        c.DrawLine(new(515, 227), new(515, 711), Line);
        Heading(c, 0, 246, 454, zh, "本局得分", "RUN SCORE");
        Heading(c, Right, 246, Column, zh, "获得徽章", "BADGES");
        c.Text(score.ToString("N0", CultureInfo.InvariantCulture), -4, 341, 458, 104, Shared.Number, Paper);
    }

    public static void Heading(Control c, float x, float y, float width, bool zh, string label, string caption)
    {
        float start = x;
        if (zh)
        {
            float w = Shared.Bold.GetStringSize(label, fontSize: 27).X;
            c.Text(label, x, y, w + 2, 27, Shared.Bold, Paper);
            start += w + 18;
        }
        int size = zh ? 14 : 23;
        float length = Shared.Label.GetStringSize(caption, fontSize: size).X;
        c.Text(caption, start, y, length + 2, size, Shared.Label, zh ? Dim : Paper);
        if (start + length + 18 < x + width)
            c.DrawLine(new(start + length + 18, y), new(x + width, y), Line);
    }

    public static void Row(Control c, int i, int count, Texture2D icon, string name, string amount, string gain, float alpha)
    {
        float h = LineHeight(count), top = 431 + i * h, y = top + h / 2;
        var color = new Color(Paper, alpha);
        c.DrawLine(new(0, top), new(454, top), new Color(Line, Line.A * alpha));
        c.DrawTextureRect(icon, new(0, y - 21, 42, 42), false, new Color(Colors.White, alpha));
        c.Text(name, 59, y, amount.Length > 0 ? 141 : 258, 23, Shared.Body, color);
        c.Text(amount, 206, y, 106, 25, Shared.Number, new Color(Dim, alpha));
        c.Text(gain, 314, y, 140, 31, Shared.Number, color, HorizontalAlignment.Right);
    }

    public static void Medal(Control c, Rect2 box, int count, Texture2D frame, Texture2D icon,
        string title, Span[] description, float alpha, bool focused)
    {
        var tint = new Color(Colors.White, alpha);
        c.DrawTextureRect(frame, box, false, tint);
        c.DrawTextureRect(icon, box, false, tint);
        if (focused) c.DrawRect(box.Grow(3), Yellow, false, 2);
        if (count > 8) return;
        float x = box.End.X + (count > 4 ? 10 : 20), y = box.GetCenter().Y;
        float width = count > 4 ? 161 : Width - x;
        c.Text(title, x, count > 4 ? y : y - 16, width, count > 4 ? 20 : 24,
            Shared.Bold, new Color(focused ? Yellow : Paper, alpha));
        if (count > 4) return;
        int size = 20;
        float Measure() => description.Sum(s => Shared.Body.GetStringSize(s.Text, fontSize: size).X);
        while (size > 14 && Measure() > width) size--;
        if (Measure() > width)
        {
            c.Text(string.Concat(description.Select(s => s.Text)), x, y + 17, width, size, Shared.Body, new Color(Dim, alpha));
            return;
        }
        foreach (var part in description)
        {
            float w = Shared.Body.GetStringSize(part.Text, fontSize: size).X;
            c.Text(part.Text, x, y + 17, w + 1, size, Shared.Body, new Color(part.Tint, alpha));
            x += w;
        }
    }

    internal readonly record struct Span(string Text, Color Tint);

    public static Span[] Description(string raw)
    {
        var parts = new List<Span>();
        var tint = Dim;
        foreach (var token in Regex.Split(raw.Replace('\n', ' '), @"(\[/?(?:blue|red|gold)\])"))
        {
            if (token.Length == 0) continue;
            switch (token)
            {
                case "[blue]": tint = new Color("95d4ff"); break;
                case "[red]": tint = new Color("ff968f"); break;
                case "[gold]": tint = new Color("edc375"); break;
                case "[/blue]" or "[/red]" or "[/gold]": tint = Dim; break;
                default: parts.Add(new(token, tint)); break;
            }
        }
        return parts.ToArray();
    }

    public static void Discovery(Control c, Rect2 box, Texture2D icon, string count, float alpha, bool focused)
    {
        var p = box.Position;
        if (p.X > Right) c.DrawLine(p + new Vector2(-9, 4), p + new Vector2(-9, 50), new Color(Line, Line.A * alpha));
        c.DrawTextureRect(icon, new(p + new Vector2(0, 4), new Vector2(46, 46)), false, new Color(Colors.White, alpha));
        c.Text(count, p.X + 51, p.Y + 27, box.Size.X - 51, 30, Shared.Number, new Color(focused ? Yellow : Paper, alpha));
        if (focused) c.DrawRect(box.Grow(1), Yellow, false, 2);
    }

    public static void Progress(Control c, bool zh, string remaining, string value, float fraction, string message)
    {
        if (zh) c.Text("历史节点解锁进度", 0, 790, 206, 23, Shared.Bold, Paper);
        c.Text("UNLOCK PROGRESS", zh ? 206 : 0, 790, 277, zh ? 13 : 22, Shared.Label, zh ? Dim : Paper);
        if (message.Length > 0) c.Text(message, 0, 751, Width, 21, Shared.Bold, Yellow, HorizontalAlignment.Center);
        c.Text(remaining, 515, 790, 309, 20, Shared.Body, Dim, HorizontalAlignment.Right);
        c.DrawLine(new(845, 776), new(845, 804), Line);
        c.Text(value.Trim('[', ']').Replace("/", " / "), 862, 790, Width - 862, 28, Shared.Number, Paper, HorizontalAlignment.Right);
        c.DrawRect(new(0, 829, Width, 12), new Color(Paper, .09f));
        for (int i = 0; i < Width - 8; i += 8)
            c.DrawLine(new(i, 841), new(i + 8, 829), Line, 2, true);
        c.DrawRect(new(0, 829, Width * Math.Clamp(fraction, 0, 1), 12), Yellow);
    }
}
