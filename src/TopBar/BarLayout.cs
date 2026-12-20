namespace SpireSelect.TopBar;

// Godot lays out each HBox in its own coordinates. Scale the native hitboxes with the art.
internal readonly record struct BarLayout(float Scale, float LeftWidth, float RightX)
{
    public const float Inset = 16, Height = 84;

    public static BarLayout Fit(float width, float left, float right)
    {
        float space = Math.Max(1, width - Inset * 2);
        float scale = Math.Min(1, space / (left + right + 24));
        float rightX = width - Inset - right * scale;
        return new(scale, Math.Max(left, MathF.Floor(space / scale - right - 24)), rightX);
    }

    public static float HealthFraction(string value)
    {
        int slash = value.IndexOf('/');
        if (slash <= 0 || !int.TryParse(value.AsSpan(0, slash), out int current) ||
            !int.TryParse(value.AsSpan(slash + 1), out int max) || max <= 0) return -1;
        return Math.Clamp((float)current / max, 0, 1);
    }
}
