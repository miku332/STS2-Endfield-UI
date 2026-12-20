using Godot;
using static SpireSelect.UiTheme;

namespace SpireSelect;

internal static class Drawing
{
    public static void Text(this Control overlay, string text, float x, float y, float w, int size, Font font,
        Color? color = null, HorizontalAlignment align = HorizontalAlignment.Left, int outline = 0)
    {
        (text, size) = TextFit.Line(text, w, size, font,
            static (face, label, points) => face.GetStringSize(label, fontSize: points).X);
        if (size == 0) return;
        var baseline = y + (font.GetAscent(size) - font.GetDescent(size)) * .5f;
        if (outline > 0) overlay.DrawStringOutline(font, new(x, baseline), text, align, w, size, outline, Ink);
        overlay.DrawString(font, new Vector2(x, baseline), text, align, w, size, color ?? Ink);
    }

    public static void Cut(this Control overlay, Rect2 r, Color color, float cut = 9)
    {
        var p = r.Position;
        var e = r.End;
        overlay.DrawColoredPolygon([p, new(e.X, p.Y), new(e.X, e.Y - cut), new(e.X - cut, e.Y), new(p.X, e.Y)], color);
    }

    public static void TrashIcon(this Control canvas, Color color)
    {
        void Stroke(params Vector2[] path) => canvas.DrawPolyline(path, color, 3, true);
        Stroke(new(3,12), new(49,12));
        Stroke(new(18,12), new(18,5), new(34,5), new(34,12));
        Stroke(new(10,12), new(13,47), new(39,47), new(42,12));
        Stroke(new(21,20), new(21,39));
        Stroke(new(31,20), new(31,39));
    }

    public static void KeyHint(this Control overlay, Control? hint, float x, float y)
    {
        if (hint == null || !hint.IsVisibleInTree()) return;
        var icon = hint.GetNodeOrNull<TextureRect>("%ControllerIcon");
        if (icon is { Visible: true, Texture: { } image })
            overlay.DrawTextureRect(image, new Rect2(x, y, 42, 42), false);
        var key = hint.GetNodeOrNull<Label>("%KeyboardLabel");
        if (key?.IsVisibleInTree() == true)
        {
            overlay.DrawRect(new(x, y, 48, 42), KeyFill);
            overlay.Text(key.Text, x + 2, y + 21, 44, 18, UiTheme.Shared.Bold, Paper, HorizontalAlignment.Center);
        }
    }

    public static void Paragraph(this Control overlay, string text, Rect2 area, int size, Color? color = null)
    {
        if (text.Length == 0 || !area.HasArea()) return;
        const TextServer.LineBreakFlag breaks = TextServer.LineBreakFlag.Mandatory |
            TextServer.LineBreakFlag.WordBound | TextServer.LineBreakFlag.Adaptive;
        var font = Shared.Body;
        Vector2 Measure() => font.GetMultilineStringSize(text, HorizontalAlignment.Left, area.Size.X, size, -1, breaks);
        while (size > 13 && Measure().Y > area.Size.Y) size--;
        var pos = area.Position + new Vector2(0, font.GetAscent(size));
        overlay.DrawMultilineString(font, pos, text, HorizontalAlignment.Left, area.Size.X,
            size, Math.Max(1, (int)(area.Size.Y / font.GetHeight(size))), color ?? Ink, breaks);
    }

    public static void Route(this Control canvas, Vector2[] points, float opacity, int[] nodes, bool dark = false)
    {
        var color = new Color(dark ? PageText : Ink, opacity);
        for (int i = 1; i < points.Length; i++)
            canvas.DrawDashedLine(points[i - 1], points[i], color, 1.5f, 6);
        foreach (var i in nodes)
        {
            var p = points[i];
            Vector2[] diamond = [p + new Vector2(0,-10),p + new Vector2(10,0),
                p + new Vector2(0,10),p + new Vector2(-10,0)];
            canvas.DrawColoredPolygon(diamond, dark ? PageBase : Sheet);
            canvas.DrawPolyline([.. diamond, diamond[0]], color, 2, true);
            canvas.DrawColoredPolygon(diamond.Select(v => p.Lerp(v, .4f)).ToArray(), color);
        }
    }

    public static void Flock(this Control canvas, (int X, int Y, float Size, int Angle)[] birds, bool dark = false)
    {
        foreach (var (x, y, size, angle) in birds)
        {
            var pos = new Vector2(x, y);
            Vector2 P(int dx, int dy) => pos + new Vector2(dx, dy).Rotated(Mathf.DegToRad(angle)) * size;
            canvas.DrawColoredPolygon([pos, P(10, 1), P(19, 7), P(25, 4), P(37, 5), P(27, 7), P(18, 12), P(11, 5)], dark ? PageText : Ink);
        }
    }

    public static void RoomHeader(this Control c, Vector2 center, string title, string subtitle, bool zh, float? halfWidth = null)
    {
        float x = center.X, y = center.Y + (zh ? 13 : 0);
        if (zh) c.Text(subtitle, x - 170, y - 45, 340, 16, Shared.Label, Colors.White, HorizontalAlignment.Center);
        float half = halfWidth ?? (zh ? 106 : 188);
        c.Text(title, x - half, y, half * 2, 52, zh ? Shared.Bold : Shared.Label, Colors.White, HorizontalAlignment.Center);
        foreach (int sign in new[] { -1, 1 })
        {
            float start = x + sign * (half + 8);
            c.DrawLine(new(start + sign * 42, y), new(start + sign * 144, y), new Color(Colors.White, .55f));
            for (int i = 0; i < 5; i++)
            {
                float p = start + sign * (4 + i * 7);
                c.DrawLine(new(p - 4, y + 6), new(p + 4, y - 6), Paper, 3, true);
            }
        }
    }

    public static void CollectionStage(this Control canvas, Rect2 area)
    {
        var center = area.GetCenter();
        canvas.DrawRect(area, Recess);
        var source = Shared.Tower.GetSize();
        var crop = area.Size / Math.Max(area.Size.X / source.X, area.Size.Y / source.Y);
        canvas.DrawTextureRectRegion(Shared.Tower, area, new((source - crop) * .34f, crop), new Color(Ink, .14f));
        canvas.DrawLine(area.Position, new(area.Position.X, area.End.Y), Rule);
        canvas.DrawLine(new(area.End.X, area.Position.Y), area.End, Rule);
        float radius = Math.Min(area.Size.X, area.Size.Y) / 2 - 45;
        canvas.DrawArc(center, radius - 16, 0, Mathf.Tau, 240, new Color(Ink, .16f), 1, true);
        canvas.DrawDashedLine(new(center.X, area.Position.Y + 20), new(center.X, area.End.Y - 20), Rule, 1, 6);
        canvas.DrawDashedLine(new(area.Position.X + 35, center.Y), new(area.End.X - 35, center.Y), Rule, 1, 6);
        for (int i = 0; i < 240; i++)
        {
            var v = Vector2.Right.Rotated(Mathf.Tau * i / 240);
            canvas.DrawLine(center + v * radius, center + v * (radius - (i % 10 == 0 ? 19 : 8)),
                new Color(Ink, i % 10 == 0 ? .55f : .28f), 1, true);
        }
        foreach (var axis in new Vector2[] { new(1,1), new(-1,1), new(1,-1), new(-1,-1) })
        {
            var corner = center + (area.Size / 2 - new Vector2(48,48)) * axis;
            canvas.DrawPolyline([corner - new Vector2(28 * axis.X, 0), corner, corner - new Vector2(0, 28 * axis.Y)], Muted, 2);
        }
    }

    public static void BrowseHint(this Control canvas, Vector2 origin, string scroll, string click, bool arrows = false)
    {
        canvas.DrawSetTransform(origin);
        canvas.DrawArc(new(0,-5), 10, Mathf.Pi, Mathf.Tau, 18, Paper, 2, true);
        canvas.DrawArc(new(0,5), 10, 0, Mathf.Pi, 18, Paper, 2, true);
        foreach (int d in new[] {-10,10}) canvas.DrawLine(new(d,-5), new(d,5), Paper, 2);
        canvas.DrawLine(new(0,-10), new(0,-3), Paper, 3);
        canvas.Text(scroll, 24, 0, 125, 20, Shared.Body, Paper);
        if (arrows)
        {
            canvas.DrawPolyline([new(158,-9),new(149,0),new(158,9)], Paper, 2, true);
            canvas.DrawPolyline([new(175,-9),new(184,0),new(175,9)], Paper, 2, true);
        }
        else canvas.DrawPolyline([new(169,-14), new(189,2), new(180,2), new(185,11), new(180,14), new(175,5), new(169,11), new(169,-14)], Paper, 2, true);
        canvas.Text(click, 206, 0, 172, 20, Shared.Body, Paper);
        canvas.DrawSetTransform(Vector2.Zero);
    }

    public static void CollectionHeader(this Control canvas, bool zh, string chinese, string english, float divider = 407)
    {
        canvas.DrawRect(new(58, 0, 32, 4), new Color("ff00f0"));
        canvas.DrawRect(new(90, 0, 32, 4), Yellow);
        canvas.DrawRect(new(122, 0, 32, 4), new Color("00ffa2"));
        canvas.DrawColoredPolygon([new(58,80), new(78,44), new(86,44), new(66,80)], Ink);
        canvas.DrawColoredPolygon([new(72,80), new(87,53), new(91,60), new(80,80)], Ink);
        canvas.DrawColoredPolygon([new(86,80), new(94,66), new(102,80)], Ink);
        if (zh) canvas.Text("// " + english, 121, 38, divider - 142, 14, Shared.Label);
        canvas.Text(zh ? chinese : english, 121, zh ? 75 : 63, divider - 143, zh ? 40 : 31, zh ? Shared.Bold : Shared.Label);
        canvas.DrawLine(new(divider, 31), new(divider, 96), Rule);
    }

    public static void MenuColors(this Control canvas)
    {
        canvas.DrawRect(new(82, 0, 32, 4), new Color("ff00f0"));
        canvas.DrawRect(new(114, 0, 32, 4), Yellow);
        canvas.DrawRect(new(146, 0, 32, 4), new Color("00ffa2"));
    }

    public static void DreadMark(this Control canvas, Vector2 origin, Color color)
    {
        void Stroke(params Vector2[] path)
        {
            for (int i = 0; i < path.Length; i++) path[i] += origin;
            canvas.DrawPolyline(path, color, 2.5f, true);
        }
        Stroke(new(4,6), new(14,15), new(22,12), new(30,15), new(40,6), new(36,25), new(29,37),
            new(22,41), new(15,37), new(8,25), new(4,6));
        Stroke(new(12,22), new(18,24), new(19,28), new(14,27), new(12,22));
        Stroke(new(32,22), new(26,24), new(25,28), new(30,27), new(32,22));
        Stroke(new(22,13), new(22,20));
    }

    public static void BlitzMark(this Control canvas)
    {
        for (int i = 0; i < 3; i++)
        {
            float x = 82 + 13 * i;
            canvas.DrawColoredPolygon([new(x, 91), new(x + 20, 52), new(x + 28, 52), new(x + 8, 91)], Ink);
        }
    }

    public static void MenuHeader(this Control canvas, bool zh, string eyebrow, string chinese, string english, float lineStart, bool dark = false)
    {
        var color = dark ? PageText : Ink;
        canvas.MenuColors();
        canvas.DrawColoredPolygon([new(82, 89), new(102, 53), new(110, 53), new(90, 89)], color);
        canvas.DrawColoredPolygon([new(96, 89), new(111, 62), new(115, 69), new(104, 89)], color);
        canvas.DrawColoredPolygon([new(110, 89), new(118, 75), new(126, 89)], color);
        if (zh) canvas.Text(eyebrow, 144, 53, 200, 13, Shared.Label, color);
        canvas.Text(zh ? chinese : english, 144, zh ? 78 : 68, lineStart - 158, 27, Shared.Bold, color);
        canvas.DrawLine(new(lineStart, 69), new(624, 69), dark ? PageRule : Rule, 1, true);
        for (int i = 0; i < 9; i++)
            canvas.DrawLine(new(570 + 6 * i, 74), new(576 + 6 * i, 65), color, 2, true);
    }
}
