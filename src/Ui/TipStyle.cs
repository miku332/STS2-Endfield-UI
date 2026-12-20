using Godot;
using static SpireSelect.UiTheme;

namespace SpireSelect;

internal static class TipStyle
{
    public static readonly Color Background = new("121212");
    private static readonly Color Line = new("515150"), Warning = new("cf5550");

    public static float StackHeight(float[] heights, float viewport, out bool wrap)
    {
        float total = 0;
        wrap = false;
        foreach (float height in heights)
        {
            if (total + height + 5 < viewport - 50) total += height + 5;
            else wrap = true;
        }
        return Math.Max(total, heights.Max());
    }

    public static void Frame(MarginContainer root, HBoxContainer row, bool debuff,
        bool titled, string kind)
    {
        var rect = new Rect2(Vector2.Zero, root.Size);
        root.DrawRect(rect, Background);
        root.DrawRect(rect.Grow(-.5f), Line, false, 1);
        root.DrawRect(new(0, 0, 6, Math.Min(44, root.Size.Y)), Yellow);
        if (!titled) return;

        var header = row.GetCombinedMinimumSize();
        float y = 14 + header.Y / 2;
        float start = 20 + header.X + 12;
        float end = root.Size.X - 20;
        float space = Shared.Body.GetStringSize(kind, fontSize: 14).X + 14;
        if (kind.Length > 0 && start + space < end)
        {
            root.Text(kind, start, y, space, 14, Shared.Body, Rule);
            start += space;
        }
        if (start < end) root.DrawLine(new(start, y), new(end, y), debuff ? Warning : Line, 1);
    }
}
