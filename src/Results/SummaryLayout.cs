using Godot;

namespace SpireSelect.Results;

internal static class SummaryLayout
{
    public const int Width = 1056;
    public const int Right = 576;
    public const int Column = Width - Right;
    public const float Zoom = .875f;
    public const float CaptionY = 63;
    public static readonly Vector2 SheetSize = new(Width, 1080);
    public static Vector2 Origin(Vector2 size) => (size - SheetSize * Zoom) / 2;
    public static float LineHeight(int count) => Math.Min(70, 280f / Math.Max(count, 1));

    public static Vector2 MenuPosition(Vector2 view, Vector2 size, Vector2 current, bool visible, bool dailyVisible) =>
        visible && !dailyVisible ? new((view.X - size.X) / 2, view.Y - 170) : current;

    public static Rect2 Badge(int index, int count)
    {
        if (count <= 3) return new(Right, 286 + 100 * index, 80, 80);
        if (count <= 4) return new(Right, 278 + 76 * index, 64, 64);
        if (count <= 8) return new(Right + index % 2 * 244, 278 + index / 2 * 76, 62, 62);
        int columns = (count + 3) / 4;
        return new(Right + index % columns * (Column / columns), 278 + index / columns * 76, 62, 62);
    }

    public static Rect2 Discovery(int index, int count)
    {
        float step = Math.Min(130, Column / (float)count);
        return new(Right + index * step, 643, Math.Min(step - 4, 96), 54);
    }

    public static (string Name, string Amount) SplitLine(string text)
    {
        int split = text.LastIndexOfAny(['：', ':']);
        return split < 0 ? (text, "") : (text[..split].Trim(), text[(split + 1)..].Trim());
    }
}
