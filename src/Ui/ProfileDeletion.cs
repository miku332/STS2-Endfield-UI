using System.Text.RegularExpressions;
using Godot;
using static SpireSelect.UiTheme;

namespace SpireSelect;

internal sealed record ProfileDeletion(string Title, string Prefix, string Slot, string Suffix, string Details, string Warning)
{
    // Use the formatted label supplied by the popup, never the active profile or a slot index.
    public static ProfileDeletion Parse(string title, string source, bool zh)
    {
        var match = Regex.Match(source.Trim(),
            @"\A([^\[\r\n]*)\[gold\]([^\[\r\n]+)\[/gold\]([^\[\r\n]+)\r?\n\r?\n\[red\]\[sine\]([^\[\r\n]+)\[/sine\]\[/red\]\z");
        var slot = match.Groups[2].Value;
        var rest = match.Groups[3].Value;
        var split = zh ? "，" : "including ";
        int index = rest.IndexOf(split, StringComparison.Ordinal);
        if (!match.Success || string.IsNullOrWhiteSpace(slot) || !title.Contains(slot, StringComparison.Ordinal) ||
            index < 0 || index + split.Length >= rest.Length || string.IsNullOrWhiteSpace(match.Groups[4].Value))
            throw new InvalidOperationException("Unexpected profile deletion message");

        int lineEnd = index + split.Length;
        return new(title, match.Groups[1].Value.TrimEnd(), slot, rest[..lineEnd].Trim(),
            rest[lineEnd..].Trim(), match.Groups[4].Value);
    }

    public static DialogLayout Layout(Vector2 viewport, bool zh) =>
        new(viewport, true, zh ? 708 : 754, zh ? 142 : 127);

    public void Paint(Control canvas, DialogLayout layout)
    {
        float width = layout.Body.Size.X;
        float center = layout.Size.X / 2;
        float y = layout.BarTop - 186;
        int size = 26;
        float Measure(string value, Font font) => font.GetStringSize(value, fontSize: size).X;
        var first = new HighlightLine(Prefix, Slot, Suffix);
        bool Fits() => first.Width(size) <= width && Measure(Details, Shared.Body) <= width && Measure(Warning, Shared.Bold) + 42 <= width;
        while (size > 20 && !Fits()) size--;
        if (!Fits()) throw new InvalidOperationException("Profile deletion message exceeds layout capacity");

        first.Paint(canvas, center, y, size);
        canvas.Text(Details, 32, y + 41, width, size, Shared.Body, Ink, HorizontalAlignment.Center);

        float warningWidth = Measure(Warning, Shared.Bold);
        float x = center - (warningWidth + 42) / 2;
        y += 105;
        canvas.DrawColoredPolygon([new(x, y + 13), new(x + 15, y - 14), new(x + 30, y + 13)], DeleteRed);
        canvas.DrawRect(new(x + 13.5f, y - 5, 3, 9), Paper);
        canvas.DrawRect(new(x + 13.5f, y + 6, 3, 3), Paper);
        canvas.Text(Warning, x + 42, y, warningWidth + 1, size, Shared.Bold, DeleteRed);
    }
}
