using Godot;
using static SpireSelect.UiTheme;

namespace SpireSelect.Modes;

internal sealed partial class StatsView
{
    private const HorizontalAlignment Center = HorizontalAlignment.Center;
    protected override void Backdrop()
    {
        canvas.DrawRect(layout.Background, Sheet);
        canvas.DrawLine(new(0, 126), new(layout.Page.Width, 126), Rule);
        if (!overall) canvas.CollectionStage(Page.Stage);
    }

    protected override void PaintContent()
    {
        canvas.CollectionHeader(zh, "角色数据", "CHARACTER STATS", 339);
        var p = Page;
        for (int i = 0; i < 2; i++)
        {
            var box = p.Tab(i);
            string english = i == 0 ? "STATISTICS" : "ACHIEVEMENTS";
            var text = i == 0 ? Paper : Muted;
            canvas.Cut(box, i == 0 ? Ink : Chip);
            float x = box.Position.X + 5;
            if (zh) canvas.Text(english, x, 48, 131, 11, theme.Label, text, Center);
            canvas.Text(zh ? i == 0 ? "统计" : "成就" : english, x, zh ? 74 : 63, 131,
                zh ? 22 : 15, zh ? theme.Bold : theme.Label, text, Center);
        }
        canvas.DrawLine(new(678, 29), new(678, 97), Rule);
        if (overall) PaintSummary();
        else
        {
            PaintRoster();
            if (portrait.Empty && roles[selected].Icon is { } icon)
                Icon(icon, p.Stage.GetCenter(), 280);
            PaintDetails(roles[selected]);
        }
    }

    private void Icon(Texture2D texture, Vector2 center, float extent)
    {
        var size = texture.GetSize() * (extent / Math.Max(1, Math.Max(texture.GetWidth(), texture.GetHeight())));
        canvas.DrawTextureRect(texture, new(center - size / 2, size), false);
    }

    private void PaintRoster()
    {
        var p = Page;
        if (p.Last > 0)
        {
            foreach (var arrow in new[] { previous, next })
            {
                bool right = arrow == next;
                var box = p.Arrow(right);
                canvas.Cut(box, arrow.IsEnabled && hot == arrow ? Yellow : Chip);
                var c = box.GetCenter();
                float d = right ? 5 : -5;
                canvas.DrawPolyline([c + new Vector2(-d,-10), c + new Vector2(d,0), c + new Vector2(-d,10)],
                    arrow.IsEnabled ? Ink : Rule, 3, true);
            }
            canvas.DrawRect(p.Rail, Rule);
            canvas.DrawRect(p.Thumb(start), Ink);
        }
        for (int col = 0; col < p.Visible; col++)
        {
            var box = p.Slot(col);
            int index = start + col;
            var role = roles[index];
            bool here = index == selected;
            canvas.Cut(box, here ? Yellow : choices[index] == hot ? Chip.Lerp(Yellow, .38f) : Recess);
            if (here) canvas.DrawRect(new(box.Position.X, box.End.Y - 4, 24, 4), Ink);
            float left = box.Position.X + 10, y = box.GetCenter().Y;
            if (role.Icon != null)
            {
                Icon(role.Icon, new(left + 31, y), 44);
                left += 59;
            }
            canvas.Text(role.Title, left, y, box.End.X - left - 14, 20, theme.Bold, Ink, Center);
        }
    }

    private void PaintDetails(Role role)
    {
        canvas.DrawSetTransform(new(Page.Details, layout.Page.Top));
        canvas.Text(role.English, 0, 195, 849, 19, theme.Label, Muted);
        canvas.Text(role.Title, 0, 258, 849, 73, theme.Bold);
        canvas.DrawRect(new(0, 332, 849, 4), Ink);
        for (int i = 0; i < 9; i++)
            canvas.DrawLine(new(753 + i * 10, 319), new(762 + i * 10, 306), Ink, 3, true);

        void Heading(string title, string caption, float x, float y)
        {
            if (zh) canvas.Text(title, x, y, 112, 24, theme.Bold);
            canvas.Text(caption, x + (zh ? title.Length * 24 + 14 : 0), y, 215, zh ? 13 : 20, theme.Label, Muted);
        }
        Heading("进阶", "ASCENSION", 0, 389);
        Heading("胜利", "WINS", 339, 389);
        Heading("败北", "LOSSES", 619, 389);
        foreach (int x in new[] { 297, 577 }) canvas.DrawLine(new(x, 376), new(x, 517), Rule);
        foreach (int y in new[] { 432, 457 })
            canvas.DrawColoredPolygon([new(0,y+24),new(21,y),new(43,y+24),new(43,y+39),new(21,y+15),new(0,y+39)], Ink);
        canvas.Text(role.Ascension, 58, 461, 220, 93, theme.Number);
        canvas.Text(role.Wins, 339, 461, 223, 93, theme.Number);
        canvas.Text(role.Losses, 619, 461, 230, 93, theme.Number);
        float wins = 552 * role.Fraction;
        canvas.DrawRect(new(297, 541, 552, 10), Rule);
        if (wins > 0) canvas.DrawRect(new(297, 541, wins, 10), Ink);
        if (wins > 2 && wins < 550) canvas.DrawRect(new(295 + wins, 541, 4, 10), Sheet);

        foreach (int y in new[] { 597, 764 }) canvas.DrawLine(new(0, y), new(849, y), Rule);
        Heading("当前连胜", "WIN STREAK", 0, 639);
        Heading("最高连胜", "BEST STREAK", 470, 639);
        Heading("游玩时间", "PLAY TIME", 0, 806);
        Heading("最快获胜", "FASTEST WIN", 470, 806);
        canvas.Text(role.Streak, 0, 696, 379, 61, theme.Number);
        canvas.Text(role.Best, 470, 696, 379, 61, theme.Number);
        canvas.Text(role.Playtime, 0, 863, 379, 61, theme.Number);
        canvas.Text(role.Fastest, 470, 863, 379, 61, theme.Number);
        canvas.DrawSetTransform(Vector2.Zero);
    }

    private void PaintSummary()
    {
        var p = Page;
        canvas.Text(zh ? "总体数据" : "OVERALL STATS", p.Summary(0).Position.X, layout.Page.Top + 210, 800, 54, theme.Bold);
        for (int i = 0; i < summary.Length; i++)
        {
            var entry = summary[i];
            var box = p.Summary(i);
            bool active = hot == cells[i];
            canvas.Cut(box, active ? Yellow : Recess, 16);
            canvas.DrawRect(new(box.Position.X, box.Position.Y, active ? box.Size.X : 64, 4), Ink);
            float x = box.Position.X + 30, y = box.GetCenter().Y;
            if (entry.Icon != null)
            {
                Icon(entry.Icon, new(x + 43, y), 86);
                x += 112;
            }
            float width = box.End.X - x - 22;
            canvas.Text(entry.Top, x, entry.Bottom.Length > 0 ? y - 22 : y, width, 30, theme.Bold);
            canvas.Text(entry.Bottom, x, entry.Top.Length > 0 ? y + 25 : y, width, 23, theme.Body, Muted);
        }
    }

    protected override void PaintFooterContent()
    {
        if (Count == 0) return;
        var box = Page.Toggle;
        bool active = hot == toggle;
        var text = active ? Ink : Paper;
        string caption = overall ? zh ? "角色数据" : "Character" : zh ? "总体数据" : "Overall";
        canvas.Cut(box, active ? Yellow : KeyFill);
        float y = box.GetCenter().Y;
        canvas.Text(caption, box.Position.X + 8, y, 132, 22, theme.Bold, text, Center);
        var c = new Vector2(box.End.X - 38, y);
        float dir = overall ? -7 : 7;
        canvas.DrawLine(c + new Vector2(-dir, dir), c + new Vector2(dir, -dir), text, 2, true);
        canvas.DrawPolyline([c + new Vector2(0,-dir), c + new Vector2(dir,-dir), c + new Vector2(dir,0)], text, 2, true);
        if (overall) return;
        float right = box.Position.X - 35;
        if (!directional && Page.Last > 0)
            canvas.BrowseHint(new(right - 358, y), zh ? "滚动浏览角色" : "Scroll", zh ? "点击切换角色" : "Select character");
        else
            canvas.Text(directional ? zh ? "左右切换角色" : "Navigate left / right" : zh ? "点击切换角色" : "Select character",
                right - 280, y, 280, 20, theme.Body, Paper, HorizontalAlignment.Right);
    }
}
