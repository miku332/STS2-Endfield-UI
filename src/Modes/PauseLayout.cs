using Godot;

namespace SpireSelect.Modes;

// Keep the final exit action separate when it is last in the native list.
internal readonly struct PauseLayout
{
    private const int Header = 154, Pitch = 86, Footer = 117;
    public Rect2 Panel { get; }
    public int Rows { get; }
    public int Capacity { get; }
    public int Last => Rows - Capacity;
    public bool HasExit { get; }
    public Rect2 Track => new(Panel.End.X - 14, Panel.Position.Y + Header, 9, Capacity * Pitch);

    public PauseLayout(ModeLayout layout, bool hasExit)
    {
        HasExit = hasExit;
        Rows = layout.Count - (hasExit ? 1 : 0);
        if (Rows < 1) throw new ArgumentOutOfRangeException(nameof(layout));
        var page = layout.Page;
        int fixedHeight = Header + 8 + 16 + (hasExit ? Footer : 0);
        Capacity = Math.Min(Rows, Math.Max(1, (int)((page.Height - fixedHeight - 88) / Pitch)));
        int height = fixedHeight + Capacity * Pitch;
        float margin = (page.Height - height) / 2;
        Panel = new(MathF.Round((page.Width - 448) / 2), MathF.Round(margin), 448, height);
    }

    public int Start(int first, int focused)
    {
        if (focused >= 0 && focused < Rows)
            first = Math.Clamp(first, focused - Capacity + 1, focused);
        return Math.Clamp(first, 0, Last);
    }

    public Rect2 Box(int index, int first)
    {
        if (HasExit && index == Rows) return new(Panel.Position.X + 20, Panel.End.Y - Footer + 16, 408, 82);
        int row = index - first;
        if (row < 0 || row >= Capacity) return default;
        return new(Panel.Position.X + 20, Panel.Position.Y + Header + row * Pitch + (row == 0 ? 0 : 8),
            408, row == 0 ? 90 : Pitch);
    }
}
