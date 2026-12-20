using System.Text.RegularExpressions;

namespace SpireSelect.Events;

internal static class EventText
{
    // Only split the exact wrapper the native button adds. If a mod supplies other
    // markup, keep its complete caption together in the original rich text control.
    public static (string Title, string Body) Split(string source)
    {
        foreach (string color in new[] { "gold", "red" })
        {
            string prefix = $"[{color}][b]", suffix = $"[/b][/{color}]\n";
            if (!source.StartsWith(prefix, StringComparison.Ordinal)) continue;
            int end = source.IndexOf(suffix, StringComparison.Ordinal);
            if (end <= prefix.Length) break;
            var title = source[prefix.Length..end];
            if (title.Contains('[') || title.Contains('\n')) break;
            return (title, source[(end + suffix.Length)..]);
        }
        return ("", source);
    }

    private static readonly Regex Colors = new(@"\[(/?)(gold|yellow|orange|red|blue|aqua|green|purple|pink)\]");

    // Preserve inline images, emphasis and the game's text effects.
    public static string OnLight(string source) => Colors.Replace(source, match =>
    {
        if (match.Groups[1].Length != 0) return "[/color]";
        var hex = match.Groups[2].Value switch
        {
            "gold" or "yellow" => "805512", "orange" => "9a470d", "red" => "ac2426",
            "green" => "086b39", "purple" => "71349b", "pink" => "9b2858",
            "aqua" => "006a69", _ => "205d89"
        };
        return $"[color=#{hex}]";
    });
}
