using System.Text.RegularExpressions;
using Godot;

namespace SpireSelect.Cards;

internal readonly record struct CardHeader(float TitleLeft, float TitleWidth, float TypeWidth)
{
    public static CardHeader Layout(bool energy, bool hand, bool focused, float typeWidth)
    {
        float left = energy ? -70 : -130;
        float type = hand && !focused ? 0 : Math.Clamp(typeWidth, 42, 74);
        return new(left, 130 - left - (type > 0 ? type + 16 : 0), type);
    }
}

internal static class CardGeometry
{
    public static bool Ordered(int glow, int face, int portrait) => glow < face && face < portrait;

    public static Vector2[] Cut(float left, float top, float right, float bottom, float cut) =>
        [new(left, top), new(right, top), new(right, bottom - cut), new(right - cut, bottom), new(left, bottom)];

    public static Vector2[] Frame => Cut(-150, -211, 150, 211, 25);
    public static Vector2[] Badge => [new(-142, -203), new(-78, -203), new(-89, -148), new(-142, -148)];
    public static Rect2 CostOffsets => new(-26, -30, 52, 60);
    public static Vector2 EnergyCenter => new(-115, TitleY);
    public static Vector2 StarCenter(bool energy) => energy ? new(EnergyCenter.X, -119) : EnergyCenter;
    // Local to the star's center, with a two-pixel keyline over the portrait.
    public static Vector2[] StarBadge => [new(-27, -27), new(31, -27), new(20, 27), new(-27, 27)];
    public static Vector2[] StarBorder => [new(-27, -29), new(33, -29), new(22, 29), new(-27, 29)];
    public static float EnchantmentShift(bool energy, bool star, float top) =>
        energy && star ? Math.Max(0, -86 - top) : 0;
    public static float TitleY => -176;
    public static Rect2 Index => new(-21, -257, 42, 36);
}

internal static class CardText
{
    // Leave texture paths, tag arguments and unrecognized effects intact. Only remap colors
    // designed for the game's dark text box, and emphasize numbers in the visible text.
    private static readonly Regex Tokens = new(@"\[img[^\]]*\].*?\[/img\]|\[[^\]]+\]|[0-9]+", RegexOptions.Singleline);

    public static string OnPaper(string source)
    {
        if (source.StartsWith("[center]", StringComparison.Ordinal) && source.EndsWith("[/center]", StringComparison.Ordinal))
            source = source[8..^9];
        return Tokens.Replace(source, match => match.Value switch
        {
            "[gold]" => "[u]", "[/gold]" => "[/u]",
            "[green]" => "[color=#087038]", "[red]" => "[color=#af2926]",
            "[purple]" => "[color=#71349b]", "[blue]" or "[aqua]" => "[color=#105e85]",
            "[orange]" or "[yellow]" => "[color=#864500]", "[pink]" => "[color=#9b2858]",
            "[/green]" or "[/red]" or "[/purple]" or "[/blue]" or "[/aqua]" or "[/orange]" or "[/yellow]" or "[/pink]" => "[/color]",
            var token when char.IsAsciiDigit(token[0]) => $"[b]{token}[/b]",
            _ => match.Value
        });
    }
}
