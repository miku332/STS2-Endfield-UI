using Godot;
using static SpireSelect.UiTheme;
using static Godot.HorizontalAlignment;

namespace SpireSelect.Combat;

internal static class CombatPaint
{
    public static void PotionMarker(Control popup) =>
        popup.DrawRect(new(popup.Size.X / 2 - 28, PotionMenuLayout.Use.Position.Y - 15, 56, 5), Yellow);

    public static void PotionButton(Control button, PotionButtonDisplay state, bool zh)
    {
        var fill = !state.Enabled ? KeyFill : state.Hot ? Yellow : Bar;
        var text = !state.Enabled ? Rule : state.Hot ? Ink : Paper;
        button.Cut(new(Vector2.Zero, button.Size), fill, 12);
        button.Text(state.Caption, 8, button.Size.Y / 2, button.Size.X - 16,
            zh ? 25 : 23, zh ? Shared.Bold : Shared.Number, text, Center);
    }

    public static void Energy(Control counter, EnergyReading value, Color charge, Texture2D icon)
    {
        var center = counter.Size * .5f + new Vector2(-2, -5);
        counter.DrawCircle(center, 65, new Color(Ink, .8f), true, -1, true);
        for (int i = 0; i < 48; i++)
        {
            var ray = Vector2.Right.Rotated(i * Mathf.Tau / 48);
            counter.DrawLine(center + ray * 80, center + ray * 85, new Color(Paper, .7f), 1, true);
        }
        float gap = Math.Min(6, 60f / value.Segments);
        float step = (270 + gap) / value.Segments;
        for (int i = 0; i < value.Segments; i++)
        {
            float start = Mathf.DegToRad(135 + i * step);
            float span = Mathf.DegToRad(step - gap);
            int points = Math.Max(8, 96 / value.Segments);
            counter.DrawArc(center, 71, start, start + span, points, KeyFill, 10, true);
            float fill = value.Fill(i);
            if (fill > 0) counter.DrawArc(center, 71, start, start + span * fill, points, charge, 10, true);
        }
        var color = value.Current == 0 ? new Color("ff685a") : Colors.White;
        if (value.Current is >= 0 and < 100 && value.Maximum is >= 0 and < 100)
        {
            float split = center.X + (value.Maximum < 10 ? 4 : -6);
            counter.Text(value.Current.ToString(), center.X - 55, center.Y - 3, split - center.X + 55, 62, Shared.Number, color, Right);
            counter.Text($"/ {value.Maximum}", split + 5, center.Y + 10, center.X + 54 - split, 27, Shared.Number, Colors.White);
        }
        else
        {
            counter.Text(value.Current.ToString(), center.X - 53, center.Y - 13, 106, 40, Shared.Number, color, Center);
            counter.Text($"/ {value.Maximum}", center.X - 49, center.Y + 19, 98, 21, Shared.Number, Paper, Center);
        }
        counter.DrawTextureRect(icon, new Rect2(center + new Vector2(-17.5f, 37), 35 * Vector2.One), false);
    }

    public static void EndTurn(Control canvas, TurnDisplay state, bool zh)
    {
        float w = canvas.Size.X, mid = canvas.Size.Y * .5f;
        float divider = MathF.Round(w * .31f);
        var text = state.Enabled ? Ink : Chip;
        var area = new Rect2(0, mid - 43, w, 86);
        canvas.Cut(area, !state.Enabled ? KeyFill : state.Focused ? Paper : Yellow, 12);
        if (state.Enabled && state.Focused) canvas.DrawRect(new(0, mid - 43, 6, 86), Yellow);
        if (state.Enabled && state.Ready) canvas.DrawRect(new(9, mid + 34, w - 27, 4), Ink);
        canvas.DrawLine(new(divider, mid - 26), new(divider, mid + 26), new Color(text, .4f), 1);
        canvas.Text("TURN", 4, mid - 19, divider - 8, 11, Shared.Label, text, Center);
        canvas.Text(state.Turn.ToString(), 6, mid + 8, divider - 12, 36, Shared.Number, text, Center);
        canvas.Text(TurnDisplay.ActionText(state.Caption, state.Turn, zh), divider + 9, mid, w - divider - 18,
            zh ? 28 : 24, zh ? Shared.Bold : Shared.Number, text, Center);
        for (int i = 0; i < 4; i++)
        {
            float x = w - 2 - i * 6;
            canvas.DrawLine(new(x, area.Position.Y), new(x - 7, area.Position.Y + 12), text, 2, true);
        }
    }
}
