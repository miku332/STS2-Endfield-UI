using Godot;

namespace SpireSelect.RestSites;

internal readonly record struct RestLayout(int Width, int Height, int Gap, int Count, float Top)
{
    public int RowWidth => Width * Count + Gap * (Count - 1);

    public static RestLayout Fit(Vector2 viewport, int count, bool multiplayer)
    {
        if (count <= 0 || viewport.Y < 600) throw new InvalidOperationException("Invalid rest site size");
        // Leave the native player hitboxes clear, including in a four-player run.
        int margin = multiplayer ? 272 : 48;
        int gap = count <= 3 ? 26 : 16;
        int width = Math.Min(416, ((int)viewport.X - margin * 2 - gap * (count - 1)) / count);
        if (width < 260) throw new InvalidOperationException("Insufficient room for rest site options");
        int height = (int)MathF.Round(160 * width / 416f);
        return new(width, height, gap, count, MathF.Round(viewport.Y / 2 - 249 * Math.Min(1, viewport.Y / 1080)));
    }

    public static Rect2 Icon(Vector2 source)
    {
        if (source.X <= 0 || source.Y <= 0) throw new InvalidOperationException("Empty rest site icon");
        var size = source * Math.Min(110 / source.X, 104 / source.Y);
        return new(new Vector2(80, 80) - size * .5f, size);
    }

    public static int AfterHeal(int hp, int max, decimal amount) => (int)Math.Min(hp + amount, max);

    public static Rect2 Preview(Vector2 viewport, Rect2 target)
    {
        float x = Math.Clamp(MathF.Round(target.GetCenter().X - 184), 12, viewport.X - 380);
        float y = Math.Min(viewport.Y - 84, MathF.Round(target.End.Y + 19));
        if (y < target.End.Y) y = Math.Max(12, MathF.Floor(target.Position.Y - 91));
        return new(x, y, 368, 72);
    }
}
