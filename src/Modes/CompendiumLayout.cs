using Godot;

namespace SpireSelect.Modes;

// The main row and the footer share a single focus order, with hidden entries omitted.
internal readonly record struct CompendiumLayout(ModeLayout Menu, int Shortcuts)
{
    public Rect2 Back => new(Menu.Left + 96, Menu.Page.BarTop + 16, 162, 72);

    public Rect2 Box(int index, float lift)
    {
        if (index >= Menu.Count)
        {
            int fromRight = Menu.Count + Shortcuts - 1 - index;
            return new(Menu.Left + 1551 - fromRight * 287, Menu.Page.BarTop + 16, 273, 72);
        }
        float x = Menu.Page.Width / 2 - (Menu.Count * 408 - 28) / 2f;
        return new(x + index * 408, Menu.Page.Top + 357 - 16 * lift, 380, 451 + 32 * lift);
    }

    public (int Left, int Right, int Up, int Down) Neighbors(int index)
    {
        int n = Menu.Count;
        if (index < n)
            return (Math.Max(0, index - 1), Math.Min(n - 1, index + 1), index,
                index == n - 1 ? n + Shortcuts - 1 : n);
        int above = n - 1 - (n + Shortcuts - 1 - index);
        return (Math.Max(n, index - 1), Math.Min(n + Shortcuts - 1, index + 1), above, index);
    }

    public static Rect2 Description(Rect2 box, float imageBottom)
    {
        float top = imageBottom + 108;
        return new(24, top, box.Size.X - 48, box.Size.Y - top - 12);
    }
}
