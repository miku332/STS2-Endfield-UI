using Godot;

namespace SpireSelect.Shops;

internal readonly record struct ShopLayout(Vector2 Origin, float Scale)
{
    public const int Columns = 7, Count = 14;
    public const float SlotScale = .8f; // Native hover tips use this final scale.

    public static ShopLayout Fit(Vector2 viewport, bool standard)
    {
        float scale = Math.Min(1, Math.Min(viewport.X / 1920, viewport.Y / 1080));
        // Fit the stock in the remaining space. The event store already has a portrait at left.
        if (standard && viewport.X > 192) scale = Math.Min(scale, (viewport.X - 192) / (1920 - 66));
        var origin = (viewport - new Vector2(1920, 1080) * scale) / 2;
        if (standard) origin.X = Math.Max(origin.X, 192 - 66 * scale);
        return new(origin.Round(), scale);
    }

    public static Rect2 Area(int index) => index switch
    {
        < 5 => new(66 + index * 255, 261, 225, 373),
        < 7 => new(1374 + (index - 5) * 255, 261, 225, 373),
        < 10 => new(66 + (index - 7) * 207, 731, 177, 192),
        < 13 => new(720 + (index - 10) * 207, 731, 177, 192),
        _ => new(1374, 731, 480, 192)
    };

    public static Vector2 Anchor(int index)
    {
        var box = Area(index);
        return index < Columns ? box.Position + new Vector2(112.5f, 158.25f) : box.GetCenter();
    }

    // The 470 x 592 sprite includes transparent space above the coin. Its visible center
    // sits 43 pixels below the texture center, including when the service is used.
    public static Vector2 RemovalOffset => new Vector2(-144, -11.5f) / SlotScale;
    public static float RemovalScale(int textureHeight) => textureHeight > 0
        ? 159f / textureHeight / SlotScale
        : throw new InvalidOperationException("Invalid card removal texture");

    public static Rect2 Hitbox(int index)
    {
        var box = Area(index);
        return new((box.Position - Anchor(index)) / SlotScale, box.Size / SlotScale);
    }

    // Preserve horizontal wrapping. For vertical moves find the nearest stocked column by X.
    public static int Neighbor(int index, Side side, int stocked)
    {
        int row = index / Columns;
        if (side is Side.Left or Side.Right)
        {
            int step = side == Side.Left ? -1 : 1;
            for (int i = 1; i < Columns; i++)
            {
                int next = row * Columns + (index + Columns + step * i) % Columns;
                if ((stocked & (1 << next)) != 0) return next;
            }
            return index;
        }
        if (side == Side.Top && row == 0 || side == Side.Bottom && row == 1) return index;
        int best = index;
        float distance = float.MaxValue;
        for (int i = (1 - row) * Columns; i < (2 - row) * Columns; i++)
        {
            if ((stocked & (1 << i)) == 0) continue;
            float delta = Math.Abs(Anchor(i).X - Anchor(index).X);
            if (delta < distance) (best, distance) = (i, delta);
        }
        return best;
    }
}
