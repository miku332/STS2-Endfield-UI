using Godot;

namespace SpireSelect.Modes;

internal readonly record struct BestiaryLayout(ModeLayout Menu)
{
    public Rect2 Stage => new(408, 127, Menu.Page.Width - 946, Menu.Page.BarTop - 127);
    public Rect2 Sidebar => new(0, 127, 408, Stage.Size.Y);
    public Rect2 Track => new(374, 43, 34, Sidebar.Size.Y - 85);
    public float Right => Stage.End.X + 46;
    public float Top => Menu.Page.Top;
    public Rect2 Mode(bool stats) => new(Right + (stats ? 220 : 0), Top + 360, 215, 66);
    public Rect2 Move(int index, int count)
    {
        float pitch = Math.Min(83, 498f / count);
        return new(Right, Top + 443 + index * pitch, 435, pitch - (count <= 6 ? 9 : 5));
    }
    public Rect2 Filter(int index, int count)
    {
        int columns = Math.Min(count, 7);
        float pitch = 441f / columns;
        return new(Right + index % columns * pitch, Top + 443 + index / columns * 68, pitch - 6, 60);
    }
    public float Jump(float top, float height) => Math.Clamp(top - 37, 0, Math.Max(0, height - Sidebar.Size.Y));
    public float Zoom(Vector2 bounds) => Math.Min(2.25f, Math.Min((Stage.Size.X - 126) / Math.Max(1, bounds.X),
        Math.Min(735, Stage.Size.Y - 114) / Math.Max(1, bounds.Y)));
}
