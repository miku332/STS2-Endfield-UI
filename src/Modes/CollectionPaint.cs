using Godot;
using static SpireSelect.UiTheme;

namespace SpireSelect.Modes;

internal abstract partial class CollectionView<T>
{
    protected override void Backdrop()
    {
        var detail = Page.Detail;
        canvas.DrawRect(layout.Background, Sheet);
        canvas.DrawRect(detail, Recess);
        var source = theme.Tower.GetSize();
        float scale = Math.Max(detail.Size.Y / source.Y, detail.Size.X / source.X);
        canvas.DrawTextureRectRegion(theme.Tower, detail, new(new Vector2(source.X * .2f, 0), detail.Size / scale), new Color(Ink, .1f));
        canvas.DrawLine(detail.Position, new(detail.Position.X, detail.End.Y), Rule);
        canvas.DrawLine(new(0, 126), new(layout.Page.Width, 126), Rule);
    }

    protected override void PaintContent()
    {
        canvas.CollectionHeader(zh, labels.Title, labels.English);
        for (int i = 0; i < sections.Length; i++)
        {
            var box = Page.Tab(i, sections.Length);
            var s = sections[i];
            canvas.Cut(box, i == active ? Yellow : Recess.Lerp(Yellow, .4f * s.State.Sweep), 10);
            var line = CardLibraryLayout.Underline(box, i == active, s.State.Sweep);
            if (line.Size.X > 0) canvas.DrawRect(line, Ink);
            var ink = s.Tab.Disabled ? new Color(Ink, .33f) : Ink;
            if (zh) canvas.Text(s.Caption, box.Position.X + 6, 49, box.Size.X - 12, 11, theme.Label, ink, HorizontalAlignment.Center);
            canvas.Text(zh ? s.Title : s.Caption, box.Position.X + 6, zh ? 74 : 63, box.Size.X - 12,
                zh ? 22 : 18, zh ? theme.Bold : theme.Label, ink, HorizontalAlignment.Center);
        }
        if (scroll.Scrollbar.Visible)
        {
            var track = Page.Track;
            track.Position += Page.List.Position;
            canvas.ScrollTrack(track, (float)scroll.Scrollbar.Ratio, Math.Clamp(Page.List.Size.Y / height, .08f, 1));
        }
        if (selected != null) PaintDetail();
    }

    private void PaintList()
    {
        try
        {
            var page = Page;
            var window = page.ListWindow(content.Position.Y);
            float left = page.Left;
            foreach (var s in sections)
            {
                if (s.Count == 0) continue;
                if (window.Intersects(new Rect2(left, s.Top, page.Width, 56)))
                    PaintHeading(s, left, left + page.Width, s.Top - window.Position.Y + 18);
                foreach (var g in s.Groups)
                {
                    float top = g.Top - window.Position.Y;
                    if (g.Name.Length > 0 && window.Intersects(new Rect2(left, g.Top, page.Width, 54)))
                    {
                        if (g.Icon != null) listArt.DrawTextureRect(g.Icon, new(left, top, 42, 42), false);
                        listArt.Text(g.Name, left + 54, top + 21, page.Width - 60, 22, theme.Bold);
                    }
                    if (g.Divider.HasArea() && window.Intersects(g.Divider))
                        listArt.DrawRect(new(g.Divider.Position - window.Position, g.Divider.Size), Rule);
                    foreach (var item in g.Items)
                    {
                        if (!window.Intersects(item.Box)) continue;
                        var box = item.Box;
                        box.Position -= window.Position;
                        bool current = ReferenceEquals(item, selected);
                        listArt.Cut(box, current ? Yellow : Recess);
                        if (current) listArt.DrawRect(CardLibraryLayout.Underline(box, true, 0), Ink);
                    }
                }
            }
        }
        catch (Exception error) { Fail(error); }
    }

    private void PaintHeading(Section s, float left, float right, float y)
    {
        float titleWidth = theme.Bold.GetStringSize(s.Title, fontSize: 29).X;
        listArt.Text(s.Title, left, y, titleWidth + 3, 29, theme.Bold);
        float x = left + titleWidth + 16;
        if (zh)
        {
            float captionWidth = theme.Label.GetStringSize(s.Caption, fontSize: 14).X;
            listArt.Text(s.Caption, x, y + 3, captionWidth + 3, 14, theme.Label, Muted);
            x += captionWidth + 20;
        }
        float noteWidth = Math.Min(right - x - 150, theme.Body.GetStringSize(s.Note, fontSize: 17).X + 3);
        listArt.Text(s.Note, x, y + 2, noteWidth, 17, theme.Body, Muted);
        listArt.DrawLine(new(x + noteWidth + 16, y), new(right - 50, y), Rule);
        for (int j = 0; j < 8; j++)
            listArt.DrawLine(new(right - 98 + j * 6, y + 4), new(right - 92 + j * 6, y - 5), Ink, 1.5f, true);
        listArt.Text(s.Count.ToString(), right - 46, y, 46, 26, theme.Number, Ink, HorizontalAlignment.Right);
    }

    protected override void PaintFooterContent()
    {
        var page = layout.Page;
        float y = page.BarTop + 52;
        if (directional)
        {
            string hint = HoverOnly ? zh ? "移动焦点查看药水详情" : "Focus a potion to see its effect"
                : zh ? "选择遗物以查看详情" : "Select a relic to inspect it";
            canvas.Text(hint, page.Width - 550, y, 492,
                20, theme.Body, Paper, HorizontalAlignment.Right);
            return;
        }
        for (int i = 0; i < 2; i++)
        {
            float x = page.Width - (i == 0 ? 327 : 169) - (HoverOnly ? 48 : 0);
            if (HoverOnly && i == 1)
            {
                canvas.DrawSetTransform(new(x - 12, y - 16));
                canvas.DrawPolyline([new(3,3), new(23,19), new(14,19), new(19,28), new(14,30),
                    new(9,21), new(3,27), new(3,3)], Paper, 2, true);
                canvas.DrawSetTransform(Vector2.Zero);
                canvas.Text(zh ? "悬停查看详情" : "Hover for details", x + 25, y, 145, 20, theme.Body, Paper);
                continue;
            }
            canvas.DrawArc(new(x, y - 5), 11, Mathf.Pi, Mathf.Tau, 18, Paper, 2, true);
            canvas.DrawArc(new(x, y + 5), 11, 0, Mathf.Pi, 18, Paper, 2, true);
            foreach (int d in new[] { -11, 11 }) canvas.DrawLine(new(x + d, y - 5), new(x + d, y + 5), Paper, 2);
            if (i == 0) canvas.DrawLine(new(x, y - 10), new(x, y - 3), Paper, 3);
            else canvas.DrawColoredPolygon([new(x - 11,y - 2), new(x - 11,y - 7), new(x - 7,y - 14), new(x,y - 16), new(x,y - 2)], Paper);
            string hint = i == 0 ? zh ? "滚动浏览" : "Scroll" : zh ? "查看详情" : "Inspect";
            canvas.Text(hint, x + 25, y, 111, 20, theme.Body, Paper);
        }
    }
}
