using Godot;
using static SpireSelect.UiTheme;

namespace SpireSelect.MainMenu;

internal sealed partial class MenuView
{
    private void Paint()
    {
        if (disposed || !active) return;
        try
        {
            Backdrop();
            Heading();
            foreach (var e in entries)
            {
                if (!e.Button.Visible) continue;
                if (e.Id < Item.Settings) PaintRow(e);
                else PaintTool(e);
            }
            if (focus?.Id is Item.Resume or Item.Abandon)
                run.Draw(canvas, layout.SaveInfo, zh);
            if (warning.Visible) status.Draw(canvas, layout, zh);
            if (release.Visible)
            {
                var version = release.Text.Replace("\r", "").Replace("\n", "   /   ");
                var box = layout.Version(warning.Visible);
                canvas.Text(version, box.Position.X, box.GetCenter().Y, box.Size.X, 18, theme.Number, Paper,
                    HorizontalAlignment.Right);
            }
        }
        catch (Exception error) { Fail(error); }
    }

    private void PaintRow(Entry e)
    {
        var r = e.Box;
        var mid = r.Size.Y / 2;
        var selected = focus == e;
        var width = selected ? r.Size.X * Mathf.SmoothStep(0, 1, highlight) : 0;
        Color Foreground(float x) => width > x ? Ink : e.Button.IsEnabled ? PageText : PageMuted;
        var color = Foreground(180);
        canvas.DrawSetTransform(r.Position);
        if (selected)
        {
            if (width > 1) canvas.Cut(new(0, 0, width, r.Size.Y), Yellow, Math.Min(21, width / 2));
            canvas.DrawRect(new(0, 0, 7, r.Size.Y), Ink);
            Line(482, mid, 530, mid, Foreground(506), 4);
            canvas.DrawPolyline([new(514, mid - 16), new(530, mid), new(514, mid + 16)], Foreground(520), 4, true);
        }
        else
        {
            Line(16, r.Size.Y, 534, r.Size.Y, PageRule);
            canvas.DrawPolyline([new(489, mid - 9), new(498, mid), new(489, mid + 9)], color, 3, true);
        }
        var bilingual = zh && e.English.Length > 0;
        if (bilingual) canvas.Text(e.English, 118, mid - 21, 327, 14, theme.Label, color);
        canvas.Text(e.Caption, 118, mid + (bilingual ? 11 : 0), 325, selected ? 36 : 32, theme.Bold, color);
        if (e.Id == Item.Timeline && notification.Visible)
        {
            canvas.DrawRect(new(424, mid - 15, 30, 30), width > 439 ? Ink : Yellow);
            canvas.Text("!", 424, mid, 30, 23, theme.Label, width > 439 ? Yellow : Ink, HorizontalAlignment.Center);
        }
        Icon(e.Id, r.Position + new Vector2(48, mid - 21), Foreground(69));
    }

    private void PaintTool(Entry e)
    {
        var r = e.Box;
        var mid = r.Size.Y / 2;
        var profile = e.Id == Item.Profile;
        var color = focus == e ? Ink : Paper;
        var x = profile ? 19 : e.Id == Item.Settings ? 34 : 48;
        var textX = x + (profile ? 54 : 48);
        var name = e.Id switch
        {
            Item.Profile => profileTitle.Text,
            Item.Notes => zh ? "更新日志" : "Patch notes",
            Item.Theme => zh ? "主题设置" : "Theme",
            _ => e.Caption
        };
        canvas.DrawSetTransform(r.Position);
        if (focus == e || profile)
            canvas.Cut(new(Vector2.Zero, r.Size), focus == e ? Yellow : Ink, 10);
        if (e.Id is Item.Notes or Item.Quit or Item.Theme) Line(0, 15, 0, 65, Muted);
        if (zh) canvas.Text(e.English, textX, mid - 14, r.Size.X - textX - 12, 11, theme.Label, color);
        canvas.Text(name, textX, mid + (zh ? 8 : 0), r.Size.X - textX - (profile ? 52 : 16),
            24, theme.Bold, color);
        if (e.Id == Item.Theme)
        {
            var light = ThemePreference.IsLight;
            string label = zh ? (light ? "浅色" : "深色") : (light ? "Light" : "Dark");
            canvas.Text(label, 198, mid + (zh ? 9 : 0), 50, 16, zh ? theme.Body : theme.Number,
                focus == e ? Ink : Chip, HorizontalAlignment.Right);
        }
        if (profile) canvas.DrawPolyline([new(178, mid - 9), new(187, mid), new(178, mid + 9)], color, 3, true);
        Icon(e.Id, r.Position + new Vector2(x, mid - (profile ? 18 : 16)), color);
        if (e.Id is Item.Notes or Item.Profile)
            canvas.KeyHint(e.Button.GetNodeOrNull<Control>("%HotkeyIcon"),
                profile ? r.Position.X - 60 : r.End.X - 50, r.Position.Y + mid - 21);
    }

    private void Icon(Item id, Vector2 position, Color color)
    {
        canvas.DrawSetTransform(position);
        void Stroke(params Vector2[] points) => canvas.DrawPolyline(points, color, 2.8f, true);
        switch (id)
        {
            case Item.Resume:
                canvas.DrawColoredPolygon([new(8, 3), new(38, 21), new(8, 39)], color);
                break;
            case Item.Abandon:
                Stroke(new(5, 5), new(37, 37));
                Stroke(new(37, 5), new(5, 37));
                break;
            case Item.Solo:
                Stroke(new(14, 10), new(19, 5), new(25, 5), new(30, 10), new(30, 18), new(25, 23), new(19, 23), new(14, 18), new(14, 10));
                Stroke(new(6, 39), new(6, 33), new(15, 27), new(29, 27), new(38, 33), new(38, 39), new(6, 39));
                break;
            case Item.Multi:
                Stroke(new(8, 14), new(12, 10), new(17, 10), new(21, 14), new(21, 21), new(17, 25), new(12, 25), new(8, 21), new(8, 14));
                Stroke(new(2, 38), new(2, 33), new(9, 28), new(20, 28), new(27, 33), new(27, 38), new(2, 38));
                Stroke(new(22, 6), new(25, 3), new(32, 3), new(36, 7), new(36, 15), new(32, 19), new(27, 19));
                Stroke(new(30, 23), new(34, 23), new(42, 29), new(42, 34), new(33, 34));
                break;
            case Item.Library:
                Stroke(new(4, 7), new(22, 12), new(40, 7), new(40, 33), new(22, 38), new(4, 33), new(4, 7));
                Stroke(new(22, 12), new(22, 38));
                for (int y = 16; y <= 23; y += 7)
                {
                    Stroke(new(10, y), new(17, y + 2));
                    Stroke(new(27, y + 2), new(34, y));
                }
                break;
            case Item.Timeline:
                Stroke(new(4, 4), new(40, 4));
                Stroke(new(4, 40), new(40, 40));
                Stroke(new(9, 4), new(9, 13), new(18, 22), new(9, 31), new(9, 40));
                Stroke(new(35, 4), new(35, 13), new(26, 22), new(35, 31), new(35, 40));
                canvas.DrawColoredPolygon([new(14, 11), new(30, 11), new(22, 19)], color);
                canvas.DrawColoredPolygon([new(14, 35), new(22, 27), new(30, 35)], color);
                break;
            case Item.Profile:
                Stroke(new(3, 4), new(23, 4), new(32, 13), new(32, 31), new(3, 31), new(3, 4));
                Stroke(new(10, 4), new(10, 14), new(23, 14), new(23, 4));
                Stroke(new(10, 31), new(10, 21), new(25, 21), new(25, 31));
                break;
            case Item.Extra:
            case Item.Settings:
                for (int y = 7; y <= 25; y += 9)
                {
                    var x = y == 16 ? 18 : 8;
                    Stroke(new(1, y), new(x, y));
                    Stroke(new(x + 6, y), new(31, y));
                    canvas.DrawRect(new(x, y - 3, 6, 6), color, false, 2);
                }
                break;
            case Item.Notes:
                canvas.DrawRect(new(3, 3, 20, 26), color, false, 2.5f);
                for (int y = 10; y <= 22; y += 6) Stroke(new(8, y), new(18, y));
                Stroke(new(23, 9), new(29, 9), new(29, 26), new(26, 29), new(23, 29));
                break;
            case Item.Theme:
                // A split disc reverses its lit half without changing the icon silhouette.
                var center = new Vector2(16, 16);
                canvas.DrawCircle(center, 14, color, false, 2.8f, true);
                float start = ThemePreference.IsLight ? Mathf.Pi * .75f : -Mathf.Pi * .25f;
                var half = new Vector2[25];
                for (int i = 0; i < half.Length; i++)
                    half[i] = center + Vector2.FromAngle(start + Mathf.Pi * i / (half.Length - 1)) * 14;
                canvas.DrawColoredPolygon(half, color);
                break;
            case Item.Quit:
                Stroke(new(17, 8), new(17, 3), new(3, 3), new(3, 29), new(17, 29), new(17, 24));
                Stroke(new(9, 16), new(30, 16));
                Stroke(new(22, 8), new(30, 16), new(22, 24));
                break;
        }
        canvas.DrawSetTransform(Vector2.Zero);
    }
}
