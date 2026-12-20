using Godot;

namespace SpireSelect.Modes;

// Coordinates on the right are relative to the clipped list. The header, portrait
// and player inventory remain fixed when a large deck scrolls.
internal readonly record struct HistoryLayout(ModeLayout Menu, int Acts, int Relics, int Cards)
{
    private float Width => Menu.Page.Width;
    public Rect2 Stage => new(0, 127, 582, Menu.Page.BarTop - 565);
    public Rect2 List => new(634, 127, Width - 692, Menu.Page.BarTop - 127);
    public Rect2 Track => new(Width - 50, 154, 42, List.Size.Y - 54);
    public Rect2 Arrow(bool newer) => new(Width - (newer ? 116 : 388), 32, 58, 62);
    public Rect2 Player(int i, int count)
    {
        float step = Math.Min(214, (Width - 1340) / Math.Max(count, 1));
        return new(393 + step * i, 29, step - 10, 68);
    }
    public Rect2 Inventory(int row, int i, int count)
    {
        float step = Math.Min(row == 0 ? 59 : 68, 330f / Math.Max(count, 1));
        return new(543 - (count - i) * step, Stage.End.Y + 263 + row * 79, step - 3, 65);
    }

    public const float RouteTop = 52;
    public float RelicTop => RouteTop + 80 + Acts * 69;
    public int RelicColumns => Math.Max(1, (int)(List.Size.X / 85));
    public int CardColumns => Math.Max(1, (int)((List.Size.X + 15) / 207));
    public float DeckTop => RelicTop + 76 + Rows(Relics, RelicColumns) * 89;
    public float Height => DeckTop + 56 + Rows(Cards, CardColumns) * 93;
    public float MaxScroll => Math.Max(0, Height - List.Size.Y);
    private static int Rows(int count, int columns) => (count + columns - 1) / columns;

    public float ActY(int row) => RouteTop + 63 + row * 69;
    public Rect2 Point(int row, int index, int count)
    {
        float step = (List.Size.X - 217) / Math.Max(17, count);
        float size = Math.Min(54, step - 1);
        return new(97 + step * (index + .5f) - size / 2, ActY(row) - 28, size, 56);
    }
    public Rect2 Relic(int i)
    {
        float step = (List.Size.X - 68) / Math.Max(1, RelicColumns - 1);
        return new(i % RelicColumns * step, RelicTop + 39 + i / RelicColumns * 89, 68, 68);
    }
    public Rect2 Card(int i)
    {
        float step = (List.Size.X + 15) / CardColumns;
        return new(i % CardColumns * step, DeckTop + 38 + i / CardColumns * 93, step - 15, 77);
    }
    public Rect2 Window(float offset) => new(0, offset, List.Size.X, List.Size.Y);
    public Rect2 HitBox(Rect2 box, float offset)
    {
        var visible = Window(offset).Intersection(box);
        if (!visible.HasArea()) return default;
        visible.Position += List.Position - new Vector2(0, offset);
        return visible;
    }
}
