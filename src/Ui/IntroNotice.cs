using Godot;
using static SpireSelect.UiTheme;

namespace SpireSelect;

internal readonly record struct HighlightLine(string Prefix, string Mark, string Suffix)
{
    public float Width(int size) => Shared.Body.GetStringSize(Prefix, fontSize: size).X +
        Shared.Bold.GetStringSize(Mark, fontSize: size).X + 20 + Shared.Body.GetStringSize(Suffix, fontSize: size).X;

    public void Paint(Control canvas, float center, float y, int size)
    {
        float x = center - Width(size) / 2;
        float before = Shared.Body.GetStringSize(Prefix, fontSize: size).X;
        float label = Shared.Bold.GetStringSize(Mark, fontSize: size).X;
        canvas.Text(Prefix, x, y, before + 1, size, Shared.Body);
        x += before + 10;
        canvas.DrawRect(new(x - 6, y - 19, label + 12, 38), Yellow);
        canvas.Text(Mark, x, y, label + 1, size, Shared.Bold);
        x += label + 10;
        canvas.Text(Suffix, x, y, Shared.Body.GetStringSize(Suffix, fontSize: size).X + 1, size, Shared.Body);
    }
}

internal sealed record IntroNotice(HighlightLine First, string Second, string Third, bool Warning)
{
    public static IntroNotice Parse(DialogKind kind, string text, bool zh)
    {
        var paragraphs = text.ReplaceLineEndings("\n").Split("\n\n");
        if (paragraphs.Length != 2 || paragraphs.Any(s => string.IsNullOrWhiteSpace(s) || s.Contains('\n')))
            throw new InvalidOperationException("Unexpected introductory message");
        bool warning = kind == DialogKind.FirstRun;
        string target = warning ? (zh ? "单人模式" : "Singleplayer") : (zh ? "杀戮尖塔" : "Slay the Spire");
        int start = paragraphs[0].IndexOf(target, StringComparison.Ordinal);
        if (start < 0) throw new InvalidOperationException("Missing introductory emphasis");
        string prefix = paragraphs[0][..start].TrimEnd();
        string rest = paragraphs[0][(start + target.Length)..].TrimStart();
        if (warning)
        {
            string suffix = !zh && rest.StartsWith("to ", StringComparison.Ordinal) ? "to" : "";
            string second = rest[suffix.Length..].TrimStart();
            if (second.Length == 0) throw new InvalidOperationException("Missing first run message");
            return new(new(prefix, target, suffix), second, paragraphs[1], true);
        }
        int split = paragraphs[1].IndexOf(zh ? "来帮你" : "to help", StringComparison.Ordinal);
        if (split <= 0) throw new InvalidOperationException("Unexpected tutorial prompt");
        return new(new(prefix, target, rest), paragraphs[1][..split].TrimEnd(), paragraphs[1][split..], false);
    }

    public static DialogLayout Layout(Vector2 viewport, bool zh) =>
        new(viewport, true, zh ? 708 : 754, zh ? 139 : 133);

    public void Paint(Control canvas, DialogLayout layout, bool zh)
    {
        float center = layout.Size.X / 2, width = layout.Body.Size.X;
        int size = zh ? 26 : 24;
        var lastFont = Warning ? Shared.Bold : Shared.Body;
        float LastWidth() => lastFont.GetStringSize(Third, fontSize: size).X + (Warning ? 42 : 0);
        bool Fits() => First.Width(size) <= width && Shared.Body.GetStringSize(Second, fontSize: size).X <= width && LastWidth() <= width;
        while (size > 20 && !Fits()) size--;
        if (!Fits()) throw new InvalidOperationException("Introductory message exceeds layout capacity");
        float step = zh ? 41 : 44;
        float y = layout.BarTop - 64;
        First.Paint(canvas, center, y - 2 * step - 20, size);
        canvas.Text(Second, 32, y - step - (Warning ? 20 : 0), width, size, Shared.Body, Ink, HorizontalAlignment.Center);
        float x = center - LastWidth() / 2;
        if (Warning)
        {
            Vector2[] triangle = [new(x + 15, y - 13), new(x + 28, y + 11), new(x + 2, y + 11)];
            canvas.DrawColoredPolygon(triangle, Yellow);
            canvas.DrawPolyline([..triangle, triangle[0]], Ink, 2.3f, true);
            canvas.DrawRect(new(x + 13.6f, y - 5, 2.8f, 8), Ink);
            canvas.DrawRect(new(x + 13.6f, y + 5, 2.8f, 2.8f), Ink);
            x += 42;
        }
        canvas.Text(Third, x, y, lastFont.GetStringSize(Third, fontSize: size).X + 1, size, lastFont);
    }
}
