using Godot;

namespace SpireSelect.Modes;

// Keep character potions in a separate three-column block, even on wider screens.
internal readonly record struct PotionLabLayout(CollectionLayout Page, int Shared, int Exclusive)
{
    public const float Inset = 34;
    private const int RoleColumns = 3;
    private const int Step = 106;
    private const int RoleWidth = RoleColumns * Step - 10;
    private bool Split => Shared > 0 && Exclusive > 0;
    private int FullColumns => (int)((Page.Width + 10) / Step);
    private int LeftColumns => Split ? (int)((Page.Width - RoleWidth - 58) / Step) : FullColumns;
    private int RightColumns => Split ? RoleColumns : FullColumns;
    private float RightStart => Split ? Page.Width - RoleWidth : 0;
    private int Rows => Math.Max((Shared + LeftColumns - 1) / LeftColumns, (Exclusive + RightColumns - 1) / RightColumns);
    public float Height => Rows == 0 ? 0 : Rows * 99 - 10;
    public float SectionHeight => Rows == 0 ? 0 : 50 + Height + 29;
    public Rect2 Divider(float top) => Split
        ? new(Page.Left + (LeftColumns * Step - 10 + RightStart) / 2, top + 57, 1, Height - 14) : default;

    public Rect2 Tile(int index, float top)
    {
        bool role = index >= Shared;
        int local = role ? index - Shared : index;
        int columns = role ? RightColumns : LeftColumns;
        return new(Page.Left + (role ? RightStart : 0) + local % columns * Step,
            top + 50 + local / columns * 99, 96, 89);
    }

    // Short lists often have several headings sharing the bottom stop. Spread those stops
    // across the available travel while keeping each selected heading and first row visible.
    public static float Jump(CollectionLayout page, float top, float lastTop, float height)
    {
        float travel = page.MaxScroll(height);
        if (lastTop <= Inset || travel <= 0) return 0;
        float proportional = travel * (top - Inset) / (lastTop - Inset);
        return Math.Clamp(proportional, Math.Max(0, top + 139 - page.List.Size.Y), page.Jump(top, height, Inset));
    }

    // A short shared row must not shift controller focus into the character block.
    public static int Nearest(float x, float[] centers)
    {
        int closest = 0;
        for (int i = 1; i < centers.Length; i++)
            if (Math.Abs(centers[i] - x) < Math.Abs(centers[closest] - x)) closest = i;
        return closest;
    }
}
