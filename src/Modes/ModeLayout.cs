using Godot;
using SpireSelect.MainMenu;

namespace SpireSelect.Modes;

internal readonly struct ModeLayout
{
    public MenuLayout Page { get; }
    public int Count { get; }
    public float Left => (Page.Width - 1920) / 2;
    public Rect2 Back => new(Left + 82, Page.BarTop + 17, 162, 70);
    public Rect2 Background => new Rect2(0, 0, Page.Width, Page.Height).Grow(24 / Page.Scale);
    public Rect2 Footer => new Rect2(0, Page.BarTop, Page.Width, 104).GrowIndividual(
        24 / Page.Scale, 0, 24 / Page.Scale, 24 / Page.Scale);

    public ModeLayout(float width, float height, int count)
    {
        if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
        Page = new MenuLayout(width, height);
        Count = count;
    }

    public Rect2 Card(int index, float focus)
    {
        var width = Count == 5 ? 332 : 380;
        var start = (Page.Width - Count * width - (Count - 1) * 24) / 2;
        var y = Page.Top + (Count == 5 ? 362 : 344);
        return new(start + index * (width + 24), y - 20 * focus, width, (Count == 5 ? 510 : 540) + 44 * focus);
    }

    public Rect2 HomeCard(int index, float progress, bool lobby)
    {
        float y = Page.Top - 12 * progress;
        return Count == 2
            ? new(Left + 82 + index * 894, y + (lobby ? 382 : 448), 862, 348 + 24 * progress)
            : new(Left + 318 + index * 436, y + (lobby ? 344 : 370), 412, 472 + 24 * progress);
    }

    public Rect2 Lobby => Count == 2
        ? new(Left + 82, Page.Top + 798, 1756, 114)
        : new(Left + 318, Page.Top + 850, 1284, 92);

    public Rect2 LanHost => new(Left + 1398, Page.Top + 178, 440, 92);

    public Rect2 RefreshButton => new(Left + 1526, Page.Top + 178, 312, 90);
    public Rect2 FriendPanel => new(Left + 82, Page.Top + 328, 1756, 598);

    public Rect2 FriendArea(float lanHeight) => FriendPanel.GrowIndividual(0, -lanHeight, 0, 0);

    public Rect2 Friend(int index, float lanHeight)
    {
        if ((uint)index >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
        var area = FriendArea(lanHeight);
        int columns = Math.Min(4, Math.Max(1, Count));
        int rows = (Count + columns - 1) / columns;
        float width = columns < 3 ? 576 : 424;
        float height = Math.Min(100, (area.Size.Y - 12 * (rows - 1)) / rows);
        int row = index / columns;
        int inRow = Math.Min(columns, Count - row * columns);
        float x = Page.Width / 2 - (inRow * (width + 20) - 20) / 2 + index % columns * (width + 20);
        return new(x, area.Position.Y + row * (height + 12), width, height);
    }

    public static Rect2 WideArtwork(float height, float progress, Vector2 source)
    {
        float edge = 10 * progress;
        float h = height - 2 * edge;
        return new(edge, edge, h * source.X / source.Y, h);
    }

    public static Rect2 Artwork(float width, float focus, Vector2 source)
    {
        var edge = 5 * focus;
        var w = width - 2 * edge;
        return new(edge, edge, w, w * source.Y / source.X);
    }

    public static Rect2 Description(Rect2 card, float artworkBottom, float progress)
    {
        var top = artworkBottom + 128;
        return new(24, top, card.Size.X - 48, card.Size.Y - top - 22 - 50 * progress);
    }

    public static bool Highlighted(Rect2 area, Vector2 pointer, bool directional, bool focused, bool enabled) =>
        enabled && MenuLayout.IsHighlighted(area, pointer, directional, focused);
}
