namespace SpireSelect.Combat;

// All edges below come from the native, animated foreground layers in the same coordinate space.
internal readonly record struct HealthBands(float Damage, float Poison, float Health, float Doom)
{
    public static HealthBands Read(float width, float damage, float poison, float health, float doom)
    {
        float Edge(float value) => width > 0 ? Math.Clamp(value / width, 0, 1) : 0;
        return new(Edge(damage), Edge(poison), Edge(health), Edge(doom));
    }

    public static float IntentWidth(float textWidth) => textWidth <= 0 ? 64 : Math.Clamp(66 + textWidth, 80, 144);
}

// Center the painted track and its reading on the original control without resizing its hitbox.
internal readonly record struct HealthLayout(float Width, float Height)
{
    public float CenterX => Width / 2;
    public float CenterY => Height / 2;
    public float Top => CenterY - 10;
    public float Bottom => CenterY + 10;
    public float TextWidth => Math.Max(0, Width - 22);
    public float PowerTop => Bottom + 6;
}
