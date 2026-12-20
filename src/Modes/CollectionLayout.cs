using Godot;

namespace SpireSelect.Modes;

internal readonly record struct CollectionLayout(ModeLayout Menu)
{
    public Rect2 Back => new(55, Menu.Page.BarTop + 16, 162, 72);
    public Rect2 List => new(0, 127, Menu.Page.Width - 563, Menu.Page.BarTop - 127);
    public Rect2 ListWindow(float contentY) => new(new Vector2(0, -contentY / Menu.Page.Scale), List.Size);
    public bool HitsTile(Vector2 mouse, float contentY, Rect2 tile) =>
        List.HasPoint(mouse) && tile.HasPoint(mouse - List.Position + ListWindow(contentY).Position);
    public Rect2 Detail => new(List.End.X, List.Position.Y, 563, List.Size.Y);
    public Rect2 Track => new(List.End.X - 66, 48, 48, List.Size.Y - 89);
    public Rect2 Description => new(Detail.Position.X + 53, 847 + Menu.Page.Top, 456, Menu.Page.BarTop - 865 - Menu.Page.Top);
    public int Columns => Math.Max(12, (int)((List.Size.X - 133) / 102));
    public float Width => Columns * 102 - 10;
    public float Left => (List.Size.X - Width - 28) / 2;
    public Rect2 Tab(int i, int count)
    {
        float step = (Menu.Page.Width - 510) / count;
        return new(462 + i * step, 29, step - 10, 68);
    }

    public Rect2 Tile(int index, float y, bool paired)
    {
        int column = index % Columns;
        float x = paired ? column * 100 + (column >= 6 ? 24 : 0) : column * 102;
        return new(Left + x, y + index / Columns * 102, paired ? 90 : 92, 92);
    }

    public float GridHeight(int count) => count == 0 ? 0 : ((count - 1) / Columns + 1) * 102 - 10;
    public float MaxScroll(float height) => Math.Max(0, height - List.Size.Y);
    public float Jump(float top, float height, float inset) => Math.Clamp(top - inset, 0, MaxScroll(height));
    public static (int Left, int Right, int Up, int Down) Neighbors(int i, int count, int above, int below) =>
        ((i + count - 1) % count, (i + 1) % count, Math.Min(i, above - 1), Math.Min(i, below - 1));
}
