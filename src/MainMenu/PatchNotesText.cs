using Godot;
using static SpireSelect.UiTheme;

namespace SpireSelect.MainMenu;

// Only the stock heading and list syntax is styled. Keep inline emphasis and the original wording.
internal static class PatchNotesText
{
    private static readonly string[] Tags = ["blue", "green", "purple", "red", "yellow"];

    internal static (int Level, string Text) Parse(string line)
    {
        var s = line.Trim();
        if ((s.StartsWith("[blue][b]") && s.EndsWith("[/b][/blue]")) ||
            (s.StartsWith("[b][blue]") && s.EndsWith("[/blue][/b]")))
            return (2, s[9..^11].TrimEnd(':', '：'));
        if (s.StartsWith("[b]") && s.EndsWith("[/b]") && s.IndexOf("[/b]", StringComparison.Ordinal) == s.Length - 4)
        {
            var heading = s[3..^4].TrimEnd(':', '：');
            foreach (var tag in Tags) heading = heading.Replace($"[{tag}]", "").Replace($"[/{tag}]", "");
            return (1, heading);
        }
        if (s.StartsWith("- ")) s = (line.StartsWith(' ') ? "    ▪  " : "▪  ") + s[2..];
        foreach (var tag in Tags)
            s = s.Replace($"[{tag}]", "[b]").Replace($"[/{tag}]", "[/b]");
        return (0, s);
    }

    public static void Populate(VBoxContainer column, string text)
    {
        column.AddThemeConstantOverride("separation", 16);
        var lines = new List<string>();
        void Flush()
        {
            if (lines.Count == 0) return;
            var paragraph = new RichTextLabel
            {
                MouseFilter = Control.MouseFilterEnum.Ignore, BbcodeEnabled = true,
                FitContent = true, ScrollActive = false, AutowrapMode = TextServer.AutowrapMode.WordSmart,
                Size = new(PatchNotesLayout.TextWidth, 0)
            };
            paragraph.AddThemeStyleboxOverride("normal", new StyleBoxEmpty());
            paragraph.AddThemeColorOverride("default_color", Ink);
            paragraph.AddThemeConstantOverride("line_separation", 9);
            paragraph.AddThemeConstantOverride("paragraph_separation", 5);
            foreach (var face in new[] { "normal", "bold", "italics", "bold_italics", "mono" })
            {
                paragraph.AddThemeFontOverride(face + "_font", face.StartsWith("bold") ? Shared.Bold : Shared.Body);
                paragraph.AddThemeFontSizeOverride(face + "_font_size", 25);
            }
            paragraph.Text = string.Join('\n', lines);
            column.AddChild(paragraph);
            lines.Clear();
        }
        foreach (var line in text.ReplaceLineEndings("\n").Split('\n'))
        {
            var (level, value) = Parse(line);
            if (level == 0 && value.Length > 0) { lines.Add(value); continue; }
            Flush();
            if (level != 0 && value.Length > 0) Heading(column, value, level == 2);
        }
        Flush();
    }

    private static void Heading(VBoxContainer column, string title, bool major)
    {
        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", major ? 28 : 16);
        var rule = new ColorRect
        {
            Color = Ink, MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            CustomMinimumSize = major ? new(0, 3) : new(7, 26),
            SizeFlagsHorizontal = major ? Control.SizeFlags.ExpandFill : Control.SizeFlags.ShrinkBegin
        };
        var caption = new Label { Text = title, MouseFilter = Control.MouseFilterEnum.Ignore };
        caption.AddThemeFontOverride("font", Shared.Bold);
        caption.AddThemeFontSizeOverride("font_size", major ? 42 : 31);
        caption.AddThemeColorOverride("font_color", Ink);
        caption.AddThemeConstantOverride("outline_size", 0);
        if (Shared.Bold.GetStringSize(title, fontSize: major ? 42 : 31).X > PatchNotesLayout.TextWidth - 40)
        {
            caption.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            caption.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            rule.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
        }
        if (!major) row.AddChild(rule);
        row.AddChild(caption);
        if (major) row.AddChild(rule);
        column.AddChild(row);
    }
}
