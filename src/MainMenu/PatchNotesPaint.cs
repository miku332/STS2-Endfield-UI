using Godot;
using static SpireSelect.UiTheme;

namespace SpireSelect.MainMenu;

internal sealed partial class PatchNotesView
{
    private void Paint()
    {
        if (disposed) return;
        try
        {
            var page = layout.Page;
            float x = layout.Left, bottom = page.BarTop;
            var c = canvas;
            c.DrawRect(new Rect2(0, 0, page.Width, page.Height).Grow(32), Sheet);
            c.DrawRect(new(-32, -32, x + 671, bottom + 32), Recess);
            c.DrawSetTransform(new(x, 0));
            c.DrawLine(new(638, 0), new(638, bottom), Rule);
            c.DrawRect(new(80, 84, 46, 6), Ink);
            c.Text(zh ? "PATCH NOTES" : "UPDATES", 142, 87, 410, 18, Shared.Label);
            c.Text(zh ? "更新日志" : "PATCH NOTES", 80, 166, 481, 92, zh ? Shared.Bold : Shared.Label);
            c.DrawRect(new(80, 278, 478, 3), Ink);
            c.Text(date.Year.ToString("D4"), 80, 328, 145, 40, Shared.Number);
            c.DrawLine(new(226, 328), new(480, 328), Rule);
            for (int i = 0; i < 12; i++)
                c.DrawLine(new(480 + 6 * i, 335), new(488 + 6 * i, 321), Ink, 2, true);
            c.Text(date.Month.ToString("D2"), 74, 414, 185, 142, Shared.Number);
            c.DrawLine(new(263, 462), new(293, 362), Muted, 6, true);
            c.Text(date.Day.ToString("D2"), 309, 414, 202, 142, Shared.Number);
            Blueprint(c, bottom);
            if (scroll.Scrollbar.Visible)
                c.ScrollTrack(layout.Track, (float)scroll.Scrollbar.Ratio,
                    Settings.SettingsLayout.Thumb(layout.Reading.Size.Y, column.Size.Y));
            c.DrawSetTransform(Vector2.Zero);
            c.DrawRect(new(-32, bottom, page.Width + 64, 136), Bar);
            Rect2 Shift(Rect2 r) => new(r.Position + new Vector2(x, 0), r.Size);
            c.DrawAction(Shift(layout.Back), ButtonRole.Back, backState, back.IsEnabled, zh, true);
            c.KeyHint(back.GetNodeOrNull<Control>("%HotkeyIcon"), x + 262, bottom + 31);
            if (previous.Visible) Pager(c, Shift(layout.Previous), prevState, true);
            if (next.Visible) Pager(c, Shift(layout.Next), nextState, false);
        }
        catch (Exception e) { Fail(e); }
    }

    private static void Blueprint(Control c, float bottom)
    {
        var tower = Shared.Tower;
        float height = Math.Min(810, bottom - 516);
        var factor = tower.GetSize().X / 1215;
        c.DrawTextureRectRegion(tower, new(0, bottom - height, 638, height),
            new(49 * factor, 0, 638 * factor, height * factor), new Color(Ink, .66f));
        var trace = new Color(Ink, .21f);
        foreach (int x in new[] { 81, 557 })
        {
            c.DrawLine(new(x, bottom - 472), new(x, bottom), trace);
            foreach (float y in new[] { bottom - 361, bottom - 135 })
            {
                if (x == 81) c.DrawLine(new(0, y), new(638, y), trace);
                c.DrawLine(new(x - 8, y), new(x + 8, y), Muted, 2);
                c.DrawLine(new(x, y - 8), new(x, y + 8), Muted, 2);
            }
        }
        c.Route([new(443, bottom), new(443, bottom - 135), new(557, bottom - 249),
            new(557, bottom - 361), new(480, bottom - 438)], .9f, [1, 2, 3, 4]);
    }

    private void Pager(Control c, Rect2 box, ButtonState state, bool older)
    {
        c.Cut(box, KeyFill, 14);
        float fill = box.Size.X * Mathf.SmoothStep(0, 1, state.Sweep);
        if (fill > 0)
        {
            var stripe = new Rect2(box.Position, new(fill, box.Size.Y));
            if (fill <= box.Size.X - 14) c.DrawRect(stripe, Yellow);
            else c.Cut(stripe, Yellow, fill - box.Size.X + 14);
        }
        var ink = state.Sweep >= .5f ? Ink : Paper;
        float y = box.GetCenter().Y + (state.Pressed ? 3 : 0);
        int sign = older ? -1 : 1;
        float x = box.GetCenter().X + sign * 55;
        c.DrawPolyline([new(x - sign * 6, y - 12), new(x + sign * 6, y), new(x - sign * 6, y + 12)], ink, 3, true);
        var label = older ? zh ? "上一期" : "Previous" : zh ? "下一期" : "Next";
        c.Text(label, box.Position.X + (older ? 61 : 15), y, 116, 25, Shared.Bold, ink, HorizontalAlignment.Center);
    }
}
