using Godot;

namespace SpireSelect.Events;

internal static class EventOptionFrame
{
    // Inset only the painted edge. Native row spacing is -4 px for ancients and +4 px for combat events.
    public static Rect2 Bounds(Vector2 size) => new(0, 6, size.X, size.Y - 12);

    internal static void Draw(Control button, bool focused)
    {
        var bounds = Bounds(button.Size);
        if (bounds.Size.X <= 20 || bounds.Size.Y <= 20) return;
        var frame = bounds.Grow(-1.5f);
        var p = frame.Position;
        var e = frame.End;
        const float cut = 16;
        button.Cut(frame, focused ? new Color("1d2020ef") : new Color("11161adb"), cut);
        button.DrawPolyline([p, new(e.X, p.Y), new(e.X, e.Y - cut), new(e.X - cut, e.Y), new(p.X, e.Y), p],
            focused ? UiTheme.Yellow : new Color("e3edf464"), focused ? 2.5f : 1.5f, true);
        if (focused) button.DrawRect(new(bounds.Position, new Vector2(7, bounds.Size.Y)), UiTheme.Yellow);
    }
}
