namespace SpireSelect.Combat;

internal readonly record struct EnergyReading(int Current, int Maximum)
{
    // Large modded energy pools use one continuous arc. Never cap the displayed value.
    public int Segments => Maximum is >= 1 and <= 12 ? Maximum : 1;
    public float Fraction => Maximum > 0 ? Math.Clamp((float)Current / Maximum, 0, 1) : 0;
    public float Fill(int segment) => Segments == 1 ? Fraction : segment < Current ? 1 : 0;

    public static EnergyReading Parse(string text)
    {
        int slash = text.IndexOf('/');
        if (slash <= 0 || !int.TryParse(text.AsSpan(0, slash), out int current) ||
            !int.TryParse(text.AsSpan(slash + 1), out int maximum))
            throw new FormatException("Unknown energy counter format");
        return new(current, maximum);
    }
}

internal readonly record struct TurnDisplay(int Turn, string Caption, bool Enabled, bool Focused, bool Ready)
{
    // Only split the two known captions. Keep native cancel and other contextual actions intact.
    public static string ActionText(string caption, int turn, bool zh) => caption switch
    {
        _ when zh && caption == $"结束第{turn}回合" => "结束回合",
        _ when !zh && caption == $"End Turn {turn}" => "END TURN",
        _ => caption
    };
}

internal static class PileLayout
{
    public static Godot.Vector2 CountCenter(bool draw, bool exhaust, Godot.Rect2 icon) =>
        exhaust ? icon.GetCenter() : new(draw ? 107 : -27, 40);
}

internal static class PotionMenuLayout
{
    // The container slides down from -25. Keep both hit areas inside the popup during entry.
    private const int Width = 160, Height = 60, Travel = 25, Gap = 5, TipGap = 12;
    public static Godot.Vector2 Size => new(Width, Travel + 2 * Height + Gap);
    public static Godot.Rect2 Use => new(0, Travel, Width, Height);
    public static Godot.Rect2 Discard => new(0, Travel + Height + Gap, Width, Height);
    public static Godot.Rect2 Tips => new(-TipGap, Travel, Width + 2 * TipGap, Size.Y - Travel);
}

internal readonly record struct PotionButtonDisplay(string Caption, bool Enabled, bool Hot)
{
    public static PotionButtonDisplay Read(string caption, bool enabled, bool directional, bool focused, bool hovered) =>
        new(caption, enabled, enabled && (directional ? focused : hovered));
}
