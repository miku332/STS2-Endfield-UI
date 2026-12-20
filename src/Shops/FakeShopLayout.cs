using Godot;

namespace SpireSelect.Shops;

internal static class FakeShopLayout
{
    public const int Columns = 3, Count = 6;
    public const float Left = 648, Width = 1184, RowHeight = 332, IconSize = 154;
    public const float ColumnWidth = Width / Columns;

    // Use the icon centre for native purchase feedback. The hitbox also covers name and price.
    public static Vector2 Anchor(int index) => new(Left + (index % Columns + .5f) * ColumnWidth,
        373 + index / Columns * RowHeight);
    public static Rect2 Area(int index) => new(Anchor(index) - new Vector2(168, 89), new(336, 284));
    public static Rect2 Hitbox(int index) => new((Area(index).Position - Anchor(index)) / ShopLayout.SlotScale,
        Area(index).Size / ShopLayout.SlotScale);

    // Keep the event's non-wrapping edges. When the opposite slot is sold, use the nearest column.
    public static int Neighbor(int index, Side side, int stocked)
    {
        int row = index / Columns;
        if (side is Side.Left or Side.Right)
        {
            int step = side == Side.Left ? -1 : 1;
            for (int next = index + step; next >= row * Columns && next < (row + 1) * Columns; next += step)
                if ((stocked & (1 << next)) != 0) return next;
            return index;
        }
        if (side == Side.Top && row == 0 || side == Side.Bottom && row == 1) return index;
        int best = index, distance = Columns;
        for (int col = 0; col < Columns; col++)
        {
            int next = (1 - row) * Columns + col;
            int delta = Math.Abs(col - index % Columns);
            if (delta < distance && (stocked & (1 << next)) != 0) (best, distance) = (next, delta);
        }
        return best;
    }
}
