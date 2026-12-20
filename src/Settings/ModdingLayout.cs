using Godot;
using SpireSelect.MainMenu;

namespace SpireSelect.Settings;

internal readonly struct ModdingLayout(float width, float height)
{
    public MenuLayout Page { get; } = new(width, height);
    public float Left => (Page.Width - 1920) / 2;
    public Rect2 List => new(80, 254, 658, Page.BarTop - 292);
    public Rect2 Track => new(746, List.Position.Y, 48, List.Size.Y);
    public Rect2 Details => new(894, 76, 976, Page.BarTop - 120);
    public Rect2 Back => new(80, Page.BarTop + 18, 166, 68);
    public Rect2 Create => new(1428, Page.BarTop + 18, 196, 68);
    public Rect2 Get => new(1644, Page.BarTop + 18, 196, 68);
    public float ScrollY(float requested, float height) => Math.Clamp(requested, Math.Min(0, List.Size.Y - height), 0);
    public bool ShowArt(float contentHeight) => contentHeight <= Details.Size.Y - 314;
}
