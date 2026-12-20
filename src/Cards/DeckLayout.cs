using Godot;
using SpireSelect.MainMenu;

namespace SpireSelect.Cards;

internal readonly struct DeckLayout(float width, float height, int count)
{
    public MenuLayout Page { get; } = new(width, height);
    public float Mid => Page.Width / 2;
    public float Footer => Page.Height - 100;
    // Leave the original side buttons room to slide in, overshoot and grow on hover.
    public float SideInset => Math.Min(192 / Page.Scale, Page.Width / 4);
    public Rect2 RemovalCost => new(300, Footer + 27, 320, 46);
    public Rect2 FooterNote => new(640, Footer + 18, Page.Width - 1280, 64);
    public Rect2 Upgrade => new(Page.Width - 316, Footer + 17, 226, 66);
    public Rect2 Sort(int index) => new(Page.Width - 830 + index * 188, 117, 176, 55);
    public Rect2 Arrow(bool next) => new(next ? Page.Width - 164 : 90, CardY - 44, 74, 88);
    public float CardY => (Footer + 76) / 2;
    public Vector2 Card(bool compare, bool original = false) => new(Mid + (compare ? (original ? -333 : 333) : 0), CardY + (compare ? 6 : 0));
    public static float Magnification(bool compare) => compare ? 1.52f : 1.72f;

    // NCardGrid uses 300 x 422 cards at 80% with 40 units between holders.
    public int Columns => count switch { <= 6 => Math.Max(1, count), 9 or 10 => 5, _ => 6 };
    public int Rows => (count + Columns - 1) / Columns;
    public float Zoom => Math.Min(count is > 0 and <= 5 ? 1.25f : .96f,
        Math.Max(.1f, (Page.Width - 2 * (SideInset + 64)) / (Columns * 280 + 20)));
    // Hover grows the native card from 80% to 100% (42.2 units at each edge).
    public const int Inset = 44;
    public Rect2 Grid => new(SideInset, 205, (Page.Width - 2 * SideInset) / Zoom, (Footer - 205) / Zoom);
    public float ContentWidth => Columns * 280 - 40 + 8;
    public float ContentHeight => Rows == 0 ? 0 : Rows * (422 * .8f + 40) - 40 + 2 * Inset;
    public float Travel => Math.Max(0, ContentHeight - Grid.Size.Y);
    public float Scroll(float y) => Travel > 0 ? Math.Clamp(y, -Travel, 0) : (Grid.Size.Y - ContentHeight) / 2;
    public Rect2 Track => new(Page.Width - SideInset - 56, 239, 48, Footer - 273);
    public Rect2 Thumb(float y)
    {
        if (Travel == 0) return default;
        float h = Math.Max(36, Track.Size.Y * Grid.Size.Y / ContentHeight);
        return new(Track.GetCenter().X - 2, Track.Position.Y - Scroll(y) / Travel * (Track.Size.Y - h), 4, h);
    }
}
