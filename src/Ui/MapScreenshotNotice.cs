using Godot;
using static SpireSelect.UiTheme;

namespace SpireSelect;

internal sealed record MapScreenshotNotice(string Caption, string Directory, string FileName)
{
    private const int PathSize = 22;
    private const TextServer.LineBreakFlag Breaks = TextServer.LineBreakFlag.WordBound | TextServer.LineBreakFlag.Adaptive;

    public static MapScreenshotNotice Parse(string source)
    {
        // Use the raw path so brackets in directory names aren't interpreted as formatting.
        var parts = source.ReplaceLineEndings("\n").Split("\n\n");
        if (parts.Length != 2 || !parts[0].StartsWith("[gold]", StringComparison.Ordinal) ||
            !parts[0].EndsWith("[/gold]", StringComparison.Ordinal) || parts[0].Length <= 13 || parts[1].Contains('\n'))
            throw new InvalidOperationException("Unexpected screenshot message");
        string path = parts[1];
        int split = path.LastIndexOfAny(['/', '\\']) + 1;
        if (split == 0 || split == path.Length) throw new InvalidOperationException("Missing screenshot location");
        return new(parts[0][6..^7], path[..split], path[split..]);
    }

    private static float Width(bool zh) => zh ? 778 : 754;
    public static DialogLayout Layout(Vector2 viewport, bool zh, float directoryHeight) =>
        new(viewport, true, Width(zh), (zh ? 138 : 131) + Math.Max(0, directoryHeight - 32));

    public DialogLayout Measure(Vector2 viewport, bool zh)
    {
        float width = Width(zh) - 120;
        var bounds = Shared.Body.GetMultilineStringSize(Directory, HorizontalAlignment.Center, width, PathSize, -1, Breaks);
        if (bounds.X > width + 1 || Shared.Bold.GetStringSize(FileName, fontSize: 18).X > width)
            throw new InvalidOperationException("Screenshot location exceeds layout capacity");
        return Layout(viewport, zh, bounds.Y);
    }

    public void Paint(Control canvas, DialogLayout layout, bool zh)
    {
        float width = layout.Size.X;
        float top = zh ? 217 : 210;
        float bottom = layout.BarTop - 43;
        canvas.Text(Caption, 32, top - 36, width - 64, zh ? 26 : 24, Shared.Body, Ink, HorizontalAlignment.Center);
        canvas.DrawRect(new(42, top, width - 84, bottom - top), Chip);
        canvas.DrawMultilineString(Shared.Body, new(60, top + 13 + Shared.Body.GetAscent(PathSize)), Directory,
            HorizontalAlignment.Center, width - 120, PathSize, -1, Ink, Breaks);
        canvas.Text(FileName, 60, bottom - 29, width - 120, PathSize, Shared.Bold, Ink, HorizontalAlignment.Center);
    }
}
