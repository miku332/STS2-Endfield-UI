using Godot;

namespace SpireSelect.MainMenu;

// Positions are in the same local coordinates for both drawing and native hit areas.
internal readonly struct MenuLayout
{
    public const int MaxExtraButtons = 2;
    public float Scale { get; }
    public float Width { get; }
    public float Height { get; }
    public float Top => (Height - 1080) / 2;
    public float BarTop => Height - 104;
    public float Inset => (Width - 1920) * .22f;
    public Rect2 Profile => new(Width - 296, 42, 216, 76);
    private float ShortcutSize => Math.Max(64, 40 / Scale);
    public Rect2 ModSettings => new(Profile.End.X - ShortcutSize, Profile.End.Y + 16, ShortcutSize, ShortcutSize);
    public Rect2 ModStatus => new(Width - 352, BarTop + 12, 272, 80);
    public Rect2 Version(bool modded) => new((modded ? ModStatus.Position.X - 32 : Width - 80) - 292, BarTop + 12, 292, 80);
    public Rect2 ModDetails(float contentHeight)
    {
        var height = Math.Clamp(contentHeight, 64, BarTop - ModSettings.End.Y - 48);
        return new(ModStatus.End.X - 664, BarTop - 16 - height, 664, height);
    }
    public Rect2 SaveInfo => new(Inset + 682, Top + 421, 458, 247);

    public MenuLayout(float width, float height)
    {
        Scale = Math.Min(width / 1920, height / 1080);
        Width = width / Scale;
        Height = height / Scale;
    }

    // Use the painted area even if another mod is currently moving the native controls.
    public static bool IsHighlighted(Rect2 box, Vector2 pointer, bool directional, bool hasFocus) =>
        directional ? hasFocus : box.HasPoint(pointer);

    public Rect2 ButtonBounds(Rect2 box, Vector2 parentPosition) =>
        new(box.Position * Scale - parentPosition, box.Size * Scale);

    public Rect2 Row(int index, int count)
    {
        const int gap = 4;
        var height = count > 5 ? 536 / count : count == 5 ? 98 : 104;
        var y = Top + (count > 4 ? 405 : 433);
        return new(Inset + 82, y + index * (height + gap), 566, height);
    }

    public Rect2 Tool(int index) => index switch
    {
        0 => new(48, BarTop + 12, 200, 80),
        1 => new(248, BarTop + 12, 244, 80),
        2 => new(492, BarTop + 12, 200, 80),
        3 => new(692, BarTop + 12, 268, 80),
        _ => throw new ArgumentOutOfRangeException(nameof(index))
    };
}
