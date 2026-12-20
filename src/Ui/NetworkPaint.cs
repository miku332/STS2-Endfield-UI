using Godot;
using SpireSelect.MainMenu;
using static SpireSelect.UiTheme;

namespace SpireSelect;

internal static class NetworkPaint
{
    public static Rect2 WaitBounds(Vector2 viewport)
    {
        var scale = new MenuLayout(viewport.X, viewport.Y).Scale;
        var size = new Vector2(610, 192) * scale;
        return new((viewport - size) / 2, size);
    }

    public static void Wait(Control canvas, bool zh, string heading, string message)
    {
        if (canvas.Size.X < 1 || canvas.Size.Y < 1) return;
        var bounds = WaitBounds(canvas.Size);
        canvas.DrawSetTransform(bounds.Position, 0, Vector2.One * (bounds.Size.X / 610));
        canvas.DrawRect(new(0, 0, 610, 192), Bar);
        canvas.DrawRect(new(0, 0, 6, 192), Yellow);
        canvas.DrawTextureRect(Shared.NetworkLink, new(41, 53, 84, 84), false);
        canvas.DrawLine(new(157, 41), new(157, 149), new Color("555653"));
        if (zh)
        {
            canvas.Text("// CONNECTION INTERRUPTED", 194, 39, 288, 14, Shared.Label, Rule);
            for (int x = 496; x < 564; x += 7)
                canvas.DrawLine(new(x, 44), new(x + 6, 35), new Color("777777"), 2, true);
        }
        canvas.Text(heading, 194, zh ? 88 : 73, 376, 48, Shared.Bold, Paper);
        canvas.Text(message, 194, zh ? 140 : 124, 376, 23, Shared.Body, Chip);
    }

    public static void TimeoutCaption(Control canvas, float width, bool zh)
    {
        const string caption = "// DISCONNECTED";
        float textWidth = zh ? Shared.Label.GetStringSize(caption, fontSize: 16).X : 0;
        float left = (width - 38 - (zh ? textWidth + 20 : 0)) / 2;
        canvas.DrawLine(new(32, 56), new(left - 20, 56), Rule);
        canvas.DrawLine(new(width - left + 20, 56), new(width - 32, 56), Rule);
        canvas.DrawTextureRect(Shared.NetworkLink, new(left, 37, 38, 38), false, Colors.Black);
        if (zh) canvas.Text(caption, left + 58, 56, textWidth + 1, 16, Shared.Label, Ink);
    }
}
