using Godot;
using static SpireSelect.UiTheme;

namespace SpireSelect.Modes;

internal sealed partial class PauseView
{
    protected override void PaintContent()
    {
        var panelBox = menu.Panel;
        canvas.DrawSetTransform(panelBox.Position);
        canvas.DrawRect(new(Vector2.Zero, panelBox.Size), Sheet);
        canvas.DrawRect(new(0, 0, 448, 6), Ink);
        for (int x = 288; x <= 438; x += 9)
            canvas.DrawLine(new(x, 18), new(x + 9, 6), Ink, 3.5f, true);
        if (zh)
        {
            canvas.DrawRect(new(44, 41, 37, 5), Ink);
            canvas.Text("PAUSED", 93, 43, 208, 16, theme.Label);
        }
        canvas.Text(zh ? heading : heading.ToUpperInvariant(), 42, zh ? 92 : 80, 258, zh ? 53 : 46,
            zh ? theme.Bold : theme.Label);
        foreach (int x in new[] { 327, 360 })
            canvas.DrawColoredPolygon([new(x,115), new(x+23,45), new(x+42,45), new(x+19,115)], Ink);
        if (menu.HasExit) canvas.DrawRect(new(0, panelBox.Size.Y - 117, 448, 117), Bar);
        canvas.DrawSetTransform(Vector2.Zero);
        if (menu.Last > 0) canvas.ScrollTrack(menu.Track, (float)first / menu.Last, (float)menu.Capacity / menu.Rows);
        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            if (!row.Box.HasArea()) continue;
            PaintRow(row, i == menu.Rows, i > first + 1);
        }
    }

    private void PaintRow(Row row, bool exit, bool divider)
    {
        canvas.DrawSetTransform(row.Box.Position);
        var size = row.Box.Size;
        if (exit) canvas.Cut(new(Vector2.Zero, size), KeyFill);
        else if (divider) canvas.DrawLine(new(24, 0), new(384, 0), new Color(Ink, .18f));
        float sweep = Mathf.SmoothStep(0, 1, row.State.Sweep);
        float fill = size.X * sweep;
        if (fill > 0)
        {
            float cut = fill - size.X + 14;
            if (cut > 0) canvas.Cut(new(0, 0, fill, size.Y), Yellow, cut);
            else canvas.DrawRect(new(0, 0, fill, size.Y), Yellow);
        }
        var ink = !row.Enabled ? new Color("888885") : exit && sweep < .2f ? Paper : Ink;
        string caption = row.Key switch
        {
            "Resume" => "RESUME", "Settings" => "SETTINGS", "Compendium" => "COMPENDIUM",
            "GiveUp" => "GIVE UP", "SaveAndQuit" => "SAVE AND QUIT", "Disconnect" => "DISCONNECT",
            _ => ""
        };
        float y = size.Y / 2 + (row.State.Pressed ? 3 : 0);
        bool paired = zh && caption.Length > 0;
        if (paired) canvas.Text(caption, 86, y - 19, 246, 13, theme.Label, exit && sweep < .2f ? Chip : Muted);
        canvas.Text(row.Text, 86, paired ? y + 10 : y, 248, 26, theme.Bold, ink);
        if (sweep > .9f)
        {
            canvas.DrawLine(new(344,y), new(380,y), Ink, 3, true);
            canvas.DrawPolyline([new(367,y-13), new(380,y), new(367,y+13)], Ink, 3, true);
        }
        canvas.DrawSetTransform(row.Box.Position + new Vector2(26, y - 16));
        PaintIcon(row.Key, ink);
    }

    private void PaintIcon(string key, Color color)
    {
        void Stroke(params Vector2[] points) => canvas.DrawPolyline(points, color, 2.3f, true);
        switch (key)
        {
            case "Resume":
                canvas.DrawColoredPolygon([new(7,3), new(29,16), new(7,29)], color);
                break;
            case "Settings":
                foreach (var (x, y) in new[] { (10,6), (22,16), (13,26) })
                {
                    Stroke(new(2,y), new(x-3,y));
                    Stroke(new(x+3,y), new(30,y));
                    canvas.DrawArc(new(x,y), 3, 0, Mathf.Tau, 18, color, 2, true);
                }
                break;
            case "Compendium":
                Stroke(new(16,8), new(10,5), new(2,5), new(2,25), new(10,25), new(16,28),
                    new(22,25), new(30,25), new(30,5), new(22,5), new(16,8), new(16,28));
                foreach (int y in new[] { 11,16 })
                {
                    Stroke(new(6,y), new(12,y+1));
                    Stroke(new(20,y+1), new(26,y));
                }
                break;
            case "GiveUp":
                Stroke(new(5,30), new(5,4), new(12,3), new(22,7), new(28,5), new(28,20), new(22,22), new(12,18), new(5,20));
                break;
            case "SaveAndQuit":
                Stroke(new(4,3), new(23,3), new(29,9), new(29,29), new(4,29), new(4,2));
                Stroke(new(10,3), new(10,12), new(22,12), new(22,3));
                Stroke(new(10,29), new(10,19), new(23,19), new(23,29));
                Stroke(new(18,6), new(18,9));
                break;
            case "Disconnect":
                Stroke(new(16,4), new(4,4), new(4,28), new(16,28));
                Stroke(new(12,16), new(30,16));
                Stroke(new(22,8), new(30,16), new(22,24));
                break;
        }
    }
}
