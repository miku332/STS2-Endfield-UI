using System.Text.RegularExpressions;
using Godot;
using MegaCrit.Sts2.Core.Localization;

namespace SpireSelect.Selection;

internal sealed record ChallengeRules(string Intro, string Heading, string[] Items, string Encounters, string? Closing = null)
{
    public static ChallengeRules ReadBlitz() => Parse(new LocString("main_menu_ui", "BLITZ_DISCLAIMER.description").GetFormattedText());

    public static ChallengeRules Parse(string description) => ParseRules(description, false);
    public static ChallengeRules ParseDread(string description) => ParseRules(description, true);

    private static ChallengeRules ParseRules(string description, bool dread)
    {
        var lines = Regex.Replace(description, @"\[[^\]]+\]", "")
            .Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length != 7) throw new FormatException("Unexpected mode description");
        var items = new string[dread ? 4 : 5];
        for (int i = 0; i < items.Length; i++)
        {
            var match = Regex.Match(lines[i + 2], $@"^{i + 1}[、.]\s*(.+)$");
            if (!match.Success) throw new FormatException("Unexpected mode rule numbering");
            items[i] = match.Groups[1].Value;
        }
        if (dread) return new(lines[0], lines[1].TrimEnd(':', '：'), items, "", lines[^1]);
        var counts = Regex.Matches(items[1], @"[0-9]+");
        if (counts.Count != 1) throw new FormatException("Unknown Blitz encounter count");
        return new(lines[0], lines[1].TrimEnd(':', '：'), items, counts[0].Value);
    }
}

internal readonly struct ChallengeLayout
{
    public static readonly Rect2 Panel = new(0, 0, 856, 746);
    public static readonly Rect2 Footer = new(0, 644, 856, 102);
    public static readonly Rect2 Confirm = new(607, 662, 195, 66);
    public static Rect2 Row(int index) => new(54, 302 + index * 61, 748, 61);
    public float Zoom { get; }
    public Rect2 PaperBounds { get; }
    public Rect2 ButtonBounds { get; }

    // Both are children of the animated native Image, whose size stays fixed on resize.
    public ChallengeLayout(Vector2 viewport, Vector2 image)
    {
        Zoom = Math.Min(viewport.X / 1920, viewport.Y / 1080);
        var origin = (image - Panel.Size * Zoom) / 2;
        PaperBounds = new(origin, Panel.Size * Zoom);
        ButtonBounds = new(origin + Confirm.Position * Zoom, Confirm.Size * Zoom);
    }
}
