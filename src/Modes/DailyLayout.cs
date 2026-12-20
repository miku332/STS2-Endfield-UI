using Godot;

namespace SpireSelect.Modes;

internal readonly struct DailyLayout(ModeLayout layout)
{
    public Rect2 Stage => Box(82, 128, 862, 387);
    public Rect2 Portrait => Stage.GrowIndividual(0, -4, 0, 0);
    public Vector2 PortraitOrigin => new(Portrait.Size.X - 248, -4);
    public Vector2 PortraitCenter => Portrait.Position + new Vector2(PortraitOrigin.X, Portrait.Size.Y / 2);
    public Rect2 Team => Box(416, 132, 528, 383);
    public Rect2 PartyHeader => Box(448, 132, 496, 74);
    public Rect2 Member(int index, int count, bool invite)
    {
        int height = count == 1 ? 98 : count == 4 && invite ? 57 : 76;
        return Box(448, 206 + index * height, 496, height);
    }
    public Rect2 Invite(int count)
    {
        var last = Member(count - 1, count, true);
        return new(last.Position.X, last.End.Y + (count == 1 ? 24 : 16), last.Size.X, 60);
    }
    public Rect2 Effect(int i) => Box(82, 600 + 109 * i, 862, 109);
    public Rect2 Table => Box(1008, 219, 830, 50);
    public Rect2 Row(int i) => Box(1008, 269 + 58 * i, 830, 58);
    public Rect2 Day => Box(1312, 148, 306, 48);
    public Rect2 DayArrow(bool next) => Box(next ? 1570 : 1312, 148, 48, 48);
    public Rect2 PageArrow(bool next) => Box(next ? 1514 : 1266, 865, 66, 46);
    public Rect2 Global => Box(1638, 146, 200, 52);
    public Rect2 Warning => new(layout.Left + 1384, layout.Page.BarTop + 23, 56, 56);
    public Rect2 Start => new(layout.Left + 1542, layout.Page.BarTop + 16, 296, 72);
    public Rect2 Unready => new(layout.Left + 82, layout.Page.BarTop + 17, 206, 70);
    private Rect2 Box(float x, float y, float w, float h) => new(layout.Left + x, layout.Page.Top + y, w, h);
}

// Results use the full width, unlike the half-width leaderboard before a run.
internal readonly struct DailyResultLayout(MainMenu.MenuLayout page)
{
    public Rect2 Board => new((page.Width - 1756) / 2, page.Top + 146, 1756, 760);
    public Rect2 Global => new(Board.End.X - 205, Board.Position.Y + 3, 200, 48);
    public Rect2 Day => new(Board.End.X - 535, Board.Position.Y + 3, 280, 48);
    public Rect2 DayArrow(bool next) => new(next ? Day.End.X - 48 : Day.Position.X, Day.Position.Y, 48, 48);
    public Rect2 Table => new(Board.Position.X, Board.Position.Y + 74, Board.Size.X, 50);
    public Rect2 Row(int index) => new(Board.Position.X, Table.End.Y + 8 + 54 * index, Board.Size.X, 54);
    public int NameSize => 24;
    public Rect2 PageArrow(bool next) => new(Board.GetCenter().X + (next ? 72 : -138), Board.End.Y - 66, 66, 46);
}
