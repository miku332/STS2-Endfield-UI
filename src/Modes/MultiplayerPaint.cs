using Godot;
using static SpireSelect.UiTheme;

namespace SpireSelect.Modes;

internal sealed partial class ModeView
{
    private void PaintHome(Card card, float progress, Color color)
    {
        var box = card.Box;
        float w = box.Size.X, h = box.Size.Y;
        var texture = card.Portrait.Texture!;
        bool wide = Count == 2;
        var art = wide ? ModeLayout.WideArtwork(h, progress, texture.GetSize())
            : ModeLayout.Artwork(w, progress, texture.GetSize());
        canvas.DrawTextureRect(texture, art, false, card.Button.IsEnabled ? Colors.White : Colors.LightGray);
        var label = card.Mode switch
        {
            Mode.Load => "HOST FROM SAVE",
            Mode.Abandon => "ABANDON SAVE",
            Mode.Join => "JOIN",
            _ => "HOST"
        };
        float x = wide ? art.End.X + 36 : 24;
        float y = wide ? 0 : art.End.Y;
        float end = w - (wide ? 36 : 24);
        float rule = y + (wide ? 166 : 88);
        float icon = wide ? 52 : 40;
        if (zh) canvas.Text(label, x, y + (wide ? 61 : 26), end - x, wide ? 16 : 13, theme.Label, color);
        canvas.Text(card.Title.Text, x, y + (wide ? 110 : 55) - (zh ? 0 : 12),
            end - x - icon - 16, wide ? 52 : 32, theme.Bold, color);
        canvas.DrawLine(new(x, rule), new(end, rule), new Color(Ink, .34f));
        float top = rule + (wide ? 22 : 12);
        canvas.Paragraph(card.Description.GetParsedText().Trim(), new(x, top, end - x, h - top - (wide ? 68 : 12)),
            wide ? 22 : 18, progress > 0 ? Ink : Muted);
        if (progress > .8f)
        {
            canvas.DrawRect(new(wide ? x : 0, h - 8, 74, 8), Ink);
            if (wide) Arrow(end, h - 49, Ink);
        }
        canvas.DrawSetTransform(box.Position + new Vector2(end - icon, y + (wide ? 74 : 22)), 0, Vector2.One * (icon / 52));
        void Stroke(params Vector2[] path) => canvas.DrawPolyline(path, color, 3, true);
        switch (card.Mode)
        {
            case Mode.Host:
                canvas.DrawCircle(new(19,14), 10, color, false, 3, true);
                Stroke(new(3,47), new(3,39), new(11,31), new(27,31), new(35,39), new(35,47));
                Stroke(new(34,22), new(50,22));
                Stroke(new(42,14), new(42,30));
                break;
            case Mode.Join:
                Stroke(new(18,16), new(18,4), new(46,4), new(46,48), new(18,48), new(18,36));
                Stroke(new(1,26), new(34,26));
                Stroke(new(23,15), new(34,26), new(23,37));
                break;
            case Mode.Load:
                Stroke(new(5,5), new(36,5), new(47,16), new(47,47), new(5,47), new(5,5));
                Stroke(new(14,5), new(14,19), new(34,19), new(34,5));
                Stroke(new(14,47), new(14,29), new(38,29), new(38,47));
                break;
            case Mode.Abandon:
                canvas.TrashIcon(color);
                break;
        }
    }

    private void Arrow(float x, float y, Color color)
    {
        canvas.DrawLine(new(x - 48, y), new(x, y), color, 4);
        canvas.DrawPolyline([new(x - 16, y - 16), new(x, y), new(x - 16, y + 16)], color, 4, true);
    }

    private void PaintNetwork(Mode mode, Vector2 size, bool active)
    {
        var color = active ? Ink : Paper;
        canvas.Cut(new(Vector2.Zero, size), active ? PanelYellow : Bar, 18);
        float mid = size.Y / 2;
        canvas.DrawRect(new(54, mid - 22, 16, 13), color, false, 2.8f);
        canvas.DrawRect(new(40, mid + 8, 16, 13), color, false, 2.8f);
        canvas.DrawRect(new(68, mid + 8, 16, 13), color, false, 2.8f);
        canvas.DrawLine(new(62, mid - 9), new(62, mid), color, 2.8f);
        canvas.DrawPolyline([new(48, mid + 8), new(48, mid), new(76, mid), new(76, mid + 8)], color, 2.8f);
        Arrow(size.X - 38, mid, color);
        bool lobby = mode == Mode.Lobby;
        string en = lobby ? "GAME LOBBY" : "LAN HOST";
        if (zh) canvas.Text(en, 112, mid - 20, 180, 13, theme.Label, color);
        canvas.Text(zh ? (lobby ? "游戏大厅" : "LAN 调试建房") : en, 112, mid + (zh ? 10 : 0),
            lobby ? 166 : 222, 32, theme.Bold, color);
        if (!lobby) return;
        canvas.DrawLine(new(296, mid - 26), new(296, mid + 26), new Color(color, .45f));
        canvas.Text(zh ? "浏览房间列表，创建或加入房间。" : "Browse, host or join a room.",
            336, mid, 416, 21, theme.Body, color);
        float start = (size.X + 640) / 2;
        var line = new Color(color, .5f);
        canvas.DrawDashedLine(new(762, mid), new(start, mid), line, 1.5f, 6);
        canvas.DrawDashedLine(new(start + 160, mid), new(size.X - 132, mid), line, 1.5f, 6);
        foreach (int side in new[] { -1, 1 })
        {
            Vector2 a = new(start + 25, mid + side * 25), b = new(start + 135, a.Y);
            canvas.DrawDashedLine(new(start, mid), a, line, 1.5f, 6);
            canvas.DrawDashedLine(a, b, line, 1.5f, 6);
            canvas.DrawDashedLine(b, new(start + 160, mid), line, 1.5f, 6);
            var p = side < 0 ? a : b;
            canvas.DrawPolyline([p + new Vector2(0,-8), p + new Vector2(8,0), p + new Vector2(0,8),
                p + new Vector2(-8,0), p + new Vector2(0,-8)], color, 2, true);
        }
    }
}
