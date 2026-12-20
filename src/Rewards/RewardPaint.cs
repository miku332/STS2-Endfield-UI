using Godot;
using static SpireSelect.UiTheme;

namespace SpireSelect.Rewards;

internal readonly record struct RewardState(bool Enabled, bool Focused, bool Pressed, bool Skip);

internal static class RewardPaint
{
    public static void Row(Control c, string category, string text, RewardState state)
    {
        var box = new Rect2(0, 0, 486, 104);
        c.DrawSetTransform(Vector2.Zero, 0, c.Size / box.Size);
        c.Cut(box.Grow(state.Focused ? 3 : 0), state.Focused ? Yellow : CommonCardEdge, state.Focused ? 21 : 18);
        c.Cut(box.Grow(-2), Ink, 17);
        c.Cut(box.Grow(-5), state.Pressed ? Yellow : state.Focused ? Raised : state.Enabled ? Sheet : Recess, 15);
        if (state.Focused) c.DrawRect(new(5, 5, 100, 94), Yellow);
        else c.DrawLine(new(105, 21), new(105, 83), Rule);
        c.Text(category, 130, 31, 330, 13, Shared.Label, state.Focused ? Ink : Muted);
        var color = state.Enabled ? Ink : Muted;
        int digits = category == "GOLD" ? text.AsSpan().IndexOfAnyExceptInRange('0', '9') : 0;
        if (digits > 0)
        {
            string amount = text[..digits];
            float w = Shared.Number.GetStringSize(amount, fontSize: 33).X + 6;
            c.Text(amount, 130, 64, w, 33, Shared.Number, color);
            c.Text(text[digits..].TrimStart(), 130 + w, 63, 330 - w, 29, Shared.Bold, color);
        }
        else c.Text(text, 130, 63, 330, category.StartsWith("CARD") ? 25 : 29, Shared.Bold, color);
        if (state.Focused) c.DrawRect(new(427, 84, 33, 5), Ink);
        else for (int i = 0; i < 6; i++)
            c.DrawLine(new(426 + i * 6, 89), new(431 + i * 6, 81), new Color("929490"), 2, true);
        c.DrawSetTransform(Vector2.Zero);
    }

    public static void Proceed(Control c, string text, RewardState state, bool zh, string? caption = null)
    {
        // Paint in local coordinates. The game owns size, pivot, animation, hints and votes.
        var box = new Rect2(Vector2.Zero, c.Size);
        if (!box.HasArea()) return;
        c.Cut(box, state.Focused ? Yellow : Rule, 16);
        c.Cut(box.Grow(-2), state.Pressed ? Yellow : Ink, 15);
        var color = state.Pressed ? Ink : state.Focused ? Yellow : Paper;
        float y = c.Size.Y / 2, left = caption == null ? 44 : 26;
        float mark = c.Size.X - (caption == null ? 64 : 84);
        float width = Math.Max(1, mark - left - 12);
        if (zh) c.Text(caption ?? (state.Skip ? "SKIP" : "PROCEED"), left, y - 16, width, 13, Shared.Label, state.Pressed ? Ink : Chip);
        c.Text(text, left, zh ? y + 10 : y, width, zh ? 27 : 22, Shared.Bold, color);
        for (int i = 0; i < 3; i++)
            c.DrawLine(new(mark + i * 9, y + 12), new(mark + 16 + i * 9, y - 12), state.Focused ? color : Rule, 3, true);
    }
}
