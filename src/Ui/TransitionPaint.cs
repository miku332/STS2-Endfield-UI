using Godot;
using static SpireSelect.UiTheme;

namespace SpireSelect;

internal static class TransitionPaint
{
    internal static void Shutter(Control canvas, float amount, bool opening, float wait, float caption, bool zh)
    {
        var viewport = canvas.GetViewportRect();
        if (viewport.Size.X < 1 || viewport.Size.Y < 1) return;
        // GameTransitionRect overscans the scene. Draw in viewport coordinates even during camera shake.
        float scale = Math.Min(viewport.Size.X / 1920, viewport.Size.Y / 1080);
        float width = viewport.Size.X / scale, height = viewport.Size.Y / scale;
        var basis = canvas.GetGlobalTransformWithCanvas().AffineInverse() *
            new Transform2D(0, Vector2.One * scale, 0, viewport.Position);
        canvas.DrawSetTransformMatrix(basis);
        float y = TransitionMotion.Edge(height, amount, opening);
        float far = opening ? -height * .2f : height * 1.2f;
        float x = width * .715f;
        // Both edges climb in the same direction. The yellow insert sits on the recessed lip.
        Vector2[] edge = [new(-4, y + 32), new(x - 64, y + 32), new(x, y - 32), new(width + 4, y - 32)];
        canvas.DrawColoredPolygon([.. edge, new(width + 4, far), new(-4, far)], Bar);
        canvas.DrawPolyline(edge, KeyFill, 10, true);
        canvas.DrawPolyline(edge, Rule, 1.5f, true);
        float lip = opening ? -1 : 1;
        float top = y - 32 + (opening ? -14 : 0);
        canvas.DrawColoredPolygon([new(x, top), new(x + 204, top), new(x + 190, top + 14), new(x - 14, top + 14)], Yellow);
        for (int i = 0; i < 8; ++i)
        {
            float tick = x - 98 - i * 12;
            canvas.DrawLine(new(tick, y + 32 + lip * 10), new(tick - 12, y + 32 + lip * 26), Rule, 3, true);
        }
        float opacity = TransitionMotion.Ramp(amount, .68f, .97f);
        if (opacity <= 0) return;
        canvas.DrawSetTransformMatrix(basis.TranslatedLocal(new(width / 2, height / 2)));
        Mark(canvas, opacity);
        caption *= opacity;
        if (caption <= 0) return;
        canvas.Text(zh ? "正在加载" : "LOADING", -210, 105, 420, zh ? 27 : 23,
            zh ? Shared.Bold : Shared.Label, new Color(Paper, caption), HorizontalAlignment.Center);
        Ticks(canvas, -68, 143, wait, caption);
    }

    // Design J, relative to the viewport centre at 1920 × 1080.
    private static readonly Vector2[] LowerLayer =
        [new(-48, 3), new(0, 26), new(48, 3), new(48, 14), new(0, 37), new(-48, 14)];
    private static readonly Vector2[] UpperLayer =
        [new(0, -36), new(48, -13), new(0, 10), new(-48, -13)];

    private static void Mark(Control c, float opacity)
    {
        c.DrawColoredPolygon(LowerLayer, new Color(Paper, opacity));
        c.DrawColoredPolygon(UpperLayer, new Color(Yellow, opacity));
    }

    // Indeterminate activity, never a fabricated percentage or a growing progress bar.
    internal static void Ticks(Control c, float x, float y, float seconds, float opacity = 1)
    {
        for (int i = 0; i < 9; i++)
        {
            float offset = Math.Abs((seconds * 1.2f % 1) * 13 - 2 - i);
            float strength = seconds < 0 ? 0 : 1 - TransitionMotion.Ramp(offset, 0, 2);
            float left = x + i * 15;
            c.DrawColoredPolygon([new(left + 5,y), new(left + 15,y), new(left + 10,y + 9), new(left,y + 9)],
                new Color(KeyFill.Lerp(Yellow, strength), opacity));
        }
    }
}
