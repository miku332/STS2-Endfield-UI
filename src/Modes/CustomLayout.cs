using Godot;

namespace SpireSelect.Modes;

internal readonly struct CustomLayout(ModeLayout layout)
{
    public const int RowHeight = 100;
    public Rect2 Stage => Box(82, 128, 760, 365);
    public Rect2 Portrait => Box(82, 128, 336, 365);
    public Rect2 PartyHeader => Box(454, 128, 388, 65);
    public Rect2 Invite => Box(454, 437, 388, 56);
    public Rect2 Unready => new(layout.Left + 82, layout.Page.BarTop + 17, 210, 70);

    public Rect2 Member(int index, int count, bool invite)
    {
        float height = Math.Min(96, (invite ? 228f : 300f) / count);
        return Box(454, 193 + index * height, 388, height);
    }

    // The first inactive modifier includes space for its group heading.
    public const int Divider = 62;
    public static int SavedRowHeight(int index, int active) =>
        index < active ? 110 : 102 + (index == active ? Divider : 0);

    // Native scroll limits include the VBox height, even when the last row ends earlier.
    public static float BottomPadding(float container, float lastRowEnd, float viewport) =>
        Math.Max(viewport, lastRowEnd) - container;

    public static float ScrollY(float requested, float lastRowEnd, float viewport) =>
        Math.Clamp(requested, Math.Min(0, viewport - lastRowEnd), 0);

    public Rect2 List => Box(910, 128, 928, 800);
    public Rect2 Track => Box(1817, 128, 32, 800);
    public Rect2 Arrow(bool next) => Box(next ? 786 : 507, 687, 56, 48);
    public Rect2 Level => Box(82, 667, 760, 88);
    public Rect2 Mode => Box(507, 772, 335, 54);
    public Rect2 Seed => Box(507, 859, 335, 54);
    public Rect2 Random => new(layout.Left + 1317, layout.Page.BarTop + 16, 213, 72);
    public Rect2 Start => new(layout.Left + 1548, layout.Page.BarTop + 16, 290, 72);

    public Rect2 Hero(int index, int count)
    {
        float step = 770f / count;
        return Box(82 + index * step, 507, step - 10, 132);
    }

    public Rect2 Thumb(float contentHeight, float offset)
    {
        if (contentHeight <= List.Size.Y) return default;
        float height = Math.Max(36, 780 * List.Size.Y / contentHeight);
        float progress = Math.Clamp(offset / (contentHeight - List.Size.Y), 0, 1);
        return Box(1834, 138 + (780 - height) * progress, 4, height);
    }

    public static int SummaryIcons(int count) => count > 8 ? 7 : count;
    private Rect2 Box(float x, float y, float w, float h) => new(layout.Left + x, layout.Page.Top + y, w, h);
}
