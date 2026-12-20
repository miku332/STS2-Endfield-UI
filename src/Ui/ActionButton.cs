using Godot;
using static SpireSelect.UiTheme;

namespace SpireSelect;

internal enum ButtonRole { Back, Cancel, Confirm, Select, Ready, Unready, Remove }

internal readonly record struct ButtonState(float Sweep, bool Pressed)
{
    public static bool Held(bool hot, bool mouseDown, bool actionDown) =>
        actionDown || (hot && mouseDown);

    public ButtonState Step(bool enabled, bool hot, bool down, float seconds, bool motion)
    {
        if (!enabled) return default;
        if (down) return new(1, true);
        float target = hot ? 1 : 0;
        return new(motion ? Mathf.MoveToward(Sweep, target, seconds / .14f) : target, false);
    }

    // The stock controls extend 40 px past the edge of the viewport.
    public static Rect2 VisibleArea(bool back, bool hint) =>
        new(back ? 40 : 0, hint ? 0 : 11, 160, hint ? 66 : 88);
}

internal static class ActionButton
{
    public static void DrawAction(this Control canvas, Rect2 box, ButtonRole role, ButtonState state,
        bool enabled, bool zh, bool footer = false)
    {
        var (en, cn) = role switch
        {
            ButtonRole.Back => ("BACK", "返回"),
            ButtonRole.Cancel => ("CANCEL", "取消"),
            ButtonRole.Remove => ("REMOVE", "移除"),
            ButtonRole.Select => ("CONFIRM", "确认选择"),
            ButtonRole.Ready => ("READY", "准备"),
            ButtonRole.Unready => ("UNREADY", "取消准备"),
            _ => ("CONFIRM", "确认")
        };
        var w = box.Size.X;
        var h = box.Size.Y;
        var cut = Math.Min(14, h * .16f);
        canvas.DrawSetTransform(box.Position);
        bool danger = role == ButtonRole.Remove;
        var fill = danger ? new Color("ba302c") : footer ? KeyFill : Ink;
        canvas.Cut(new(Vector2.Zero, box.Size), enabled ? fill : Chip, cut);
        if (enabled && state.Sweep > 0)
        {
            float edge = w * Mathf.SmoothStep(0, 1, state.Sweep);
            float clip = Math.Max(0, edge - (w - cut));
            var highlight = danger ? new Color("da4036") : Yellow;
            if (clip == 0) canvas.DrawRect(new(0, 0, edge, h), highlight);
            else canvas.Cut(new(0, 0, edge, h), highlight, clip);
        }
        canvas.DrawFeedback(box.Size, enabled, state.Pressed);
        var ink = !enabled ? Muted : !danger && state.Sweep >= .5f ? Ink : Paper;
        bool wide = w > 200;
        bool arrow = role == ButtonRole.Select;
        float y = h * .5f + (state.Pressed ? 3 : 0);
        float x = arrow ? 30 : wide ? 94 : 62;
        float room = w - x - (arrow ? 84 : 12);
        if (zh) canvas.Text(en, x, y - 16, room, 12, Shared.Label, ink);
        canvas.Text(zh ? cn : en, x, y + (zh ? 9 : 0), room, wide ? 29 : 25, Shared.Bold, ink);
        canvas.DrawSetTransform(new Vector2(box.Position.X + (arrow ? w - 48 : wide ? 50 : 31), box.Position.Y + y));
        switch (role)
        {
            case ButtonRole.Select:
            case ButtonRole.Back:
                int d = arrow ? 1 : -1;
                canvas.DrawLine(new(-16 * d, 0), new(16 * d, 0), ink, 3);
                canvas.DrawPolyline([new(4 * d,-12), new(16 * d,0), new(4 * d,12)], ink, 3, true);
                break;
            case ButtonRole.Cancel:
            case ButtonRole.Unready:
                canvas.DrawLine(new(-10,-10), new(10,10), ink, 3, true);
                canvas.DrawLine(new(-10,10), new(10,-10), ink, 3, true);
                break;
            default:
                int offset = role == ButtonRole.Ready ? -5 : 0;
                canvas.DrawPolyline([new(offset-13,0), new(offset-4,9), new(offset+12,-9)], ink, 3, true);
                if (role == ButtonRole.Ready)
                    canvas.DrawPolyline([new(-2,6), new(1,9), new(17,-9)], ink, 3, true);
                break;
        }
        canvas.DrawSetTransform(Vector2.Zero);
    }

    public static void DrawFeedback(this Control canvas, Vector2 size, bool enabled, bool pressed)
    {
        float w = size.X;
        if (!enabled)
        {
            for (int i = 1; i <= 4; i++)
                canvas.DrawLine(new(w - 6 * i - 8, 14), new(w - 6 * i, 3), Rule, 2, true);
        }
        else if (pressed)
        {
            canvas.DrawRect(new(0, 0, w, 5), Ink);
            canvas.DrawColoredPolygon([new(w-21,0), new(w,0), new(w,21)], Ink);
        }
    }
}
