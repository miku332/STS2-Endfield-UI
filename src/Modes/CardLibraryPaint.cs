using Godot;
using static SpireSelect.UiTheme;

namespace SpireSelect.Modes;

internal sealed partial class CardLibraryView
{
    protected override void Backdrop()
    {
        var page = layout.Page;
        var gridArea = Library.Grid;
        canvas.DrawRect(layout.Background, Sheet);
        canvas.DrawRect(gridArea, Recess);
        canvas.DrawTextureRect(theme.Tower, new(page.Width - 1920, page.BarTop - 1140, 1920, 1280), false, new Color(Ink, .13f));
        canvas.DrawRect(new(-24, 0, 432, page.BarTop), Sheet);
        canvas.DrawRect(new(0, -24, page.Width, 151), Sheet);
        canvas.DrawLine(new(0, 126), new(page.Width, 126), Rule);
        canvas.DrawLine(new(407, 127), new(407, page.BarTop), Rule);
    }

    protected override void PaintContent()
    {
        DrawHeading();
        DrawSearch();
        DrawSorts();
        DrawGroup(191, "卡池", "CARD POOL", 220);
        DrawGroup(418, "类型", "TYPE", 171);
        DrawGroup(615, "稀有度", "RARITY", 213);
        DrawGroup(812, "耗能", "COST", 172);
        foreach (var p in pools) if (p.Button.Visible) DrawTile(p, true, false);
        for (int i = 0; i < filters.Length; i++) DrawTile(filters[i], false, i >= 8);
        var area = Library.Grid;
        if (empty.Visible)
            canvas.Text(empty.GetParsedText(), area.Position.X + 20, area.GetCenter().Y, area.Size.X - 40,
                32, theme.Bold, Muted, HorizontalAlignment.Center);
        if (scrollbar.Visible)
        {
            float fraction = area.Size.Y / Math.Max(area.Size.Y, content.Size.Y - 320);
            canvas.ScrollTrack(Library.Track, (float)scrollbar.Ratio, Math.Clamp(fraction, .08f, 1));
        }
    }

    private void DrawHeading()
    {
        canvas.CollectionHeader(zh, "卡牌总览", "CARD LIBRARY");
        var pool = pools.FirstOrDefault(t => t.Button.Visible && t.Selected);
        if (zh) canvas.Text(pool?.Caption ?? "CARD POOL", 468, 41, 180, 14, theme.Label);
        canvas.Text(pool?.Text ?? (zh ? "未选卡池" : "NO POOL"), 468, zh ? 74 : 63, 171, zh ? 33 : 25, zh ? theme.Bold : theme.Label);
        float divider = zh && pool?.Text.Length <= 4 ? 622 : 655;
        canvas.DrawLine(new(divider, 43), new(divider, 82), Rule);
        var number = results.ToString();
        float width = Math.Min(136, theme.Number.GetStringSize(number, fontSize: 36).X);
        canvas.Text(number, divider + 22, 63, width + 2, 36, theme.Number);
        canvas.Text(zh ? "张牌" : results == 1 ? "card" : "cards", divider + 30 + width, 67, 96, 18, theme.Bold);
    }

    private void DrawSearch()
    {
        var box = Library.Search;
        var center = box.GetCenter();
        var lens = new Vector2(box.Position.X + 26, center.Y - 3);
        canvas.DrawRect(box, Raised);
        canvas.DrawArc(lens, 8, 0, Mathf.Tau, 32, Ink, 2.5f, true);
        canvas.DrawLine(lens + new Vector2(6, 6), lens + new Vector2(13, 13), Ink, 2.5f, true);
        canvas.DrawRect(new(box.Position.X, box.End.Y - 2, box.Size.X, 2), Ink);
        if (search.TextArea.HasFocus()) canvas.DrawRect(new(box.Position.X, box.End.Y, box.Size.X, 4), Yellow);
        if (search.Text.Length == 0 && !clearHot) return;
        var cross = new Vector2(box.End.X - 24, center.Y);
        if (clearHot) canvas.Cut(new(cross - new Vector2(17, 17), new(34, 34)), Yellow, 5);
        foreach (int sign in new[] { -1, 1 })
        {
            var d = new Vector2(7, sign * 7);
            canvas.DrawLine(cross - d, cross + d, Ink, 2, true);
        }
    }

    private void DrawSorts()
    {
        for (int i = 0; i < sorts.Length; i++)
        {
            var t = sorts[i];
            var box = t.Box;
            bool active = false, descending = false;
            for (int j = 0; j < priority.Count; j++)
            {
                var order = CardLibraryLayout.SortKey(priority[j]);
                if (order.Index != i) continue;
                active = j == 0;
                descending = order.Descending;
                break;
            }
            var color = active ? Colors.White : Ink;
            canvas.Cut(box, active ? Ink : Recess, 10);
            Underline(t, Yellow);
            canvas.Text(t.Text, box.Position.X + 10, box.GetCenter().Y, box.Size.X - 50, 20, theme.Bold, color, HorizontalAlignment.Center);
            var arrow = new Vector2(box.End.X - 30, box.GetCenter().Y);
            var dir = new Vector2(0, descending ? 7 : -7);
            var side = new Vector2(6, 0);
            var stroke = new Color(color, active ? 1 : .43f);
            canvas.DrawLine(arrow - dir, arrow + dir, stroke, 2, true);
            canvas.DrawPolyline([arrow - side, arrow + dir, arrow + side], stroke, 2, true);
        }
    }

    private void DrawGroup(float y, string cn, string en, float start)
    {
        y += layout.Page.Top;
        canvas.Text(zh ? cn : en, 55, y, start - 65, 24, zh ? theme.Bold : theme.Label);
        if (zh)
        {
            float x = 69 + cn.Length * 24;
            canvas.Text(en, x, y + 5, start - x - 8, 12, theme.Label, Muted);
        }
        canvas.DrawLine(new(start, y), new(362, y), Rule);
        if (cn == "卡池") for (int i = 0; i < 8; i++)
            canvas.DrawLine(new(314 + 6 * i, y + 4), new(320 + 6 * i, y - 5), Ink, 1.5f, true);
    }

    private void DrawTile(Tile t, bool pool, bool cost)
    {
        var b = t.Box;
        var center = b.GetCenter();
        bool selected = t.Button.IsEnabled && t.Selected;
        Color color = t.Button.IsEnabled ? Ink : new Color(Ink, .34f);
        canvas.Cut(b, selected ? Yellow : Recess.Lerp(Yellow, t.State.Sweep * .38f), 8);
        Underline(t, Ink, selected);
        if (t.Icon != null)
        {
            float side = pool ? 46 : 25;
            var size = t.Icon.GetSize();
            size *= side / Math.Max(size.X, size.Y);
            var p = pool ? center : center - new Vector2(zh ? 25 : 37, 0);
            canvas.DrawTextureRect(t.Icon, new(p - size / 2, size), false);
        }
        if (pool) return;
        float indent = t.Icon == null ? 0 : 35;
        canvas.Text(t.Text, b.Position.X + indent + 5, center.Y, b.Size.X - indent - 10, cost ? 25 : 20,
            cost ? theme.Number : theme.Bold, color, HorizontalAlignment.Center);
    }

    private void Underline(Tile t, Color color, bool selected = false)
    {
        var line = CardLibraryLayout.Underline(t.Box, selected, t.State.Sweep);
        if (line.Size.X > 0) canvas.DrawRect(line, color);
    }

    protected override void PaintFooterContent()
    {
        canvas.DrawSetTransform(Vector2.Zero);
        foreach (var t in options)
        {
            var box = t.Box;
            var p = box.Position + new Vector2(12, 19);
            canvas.CheckBoxFrame(new(p, new(26, 26)), t.Selected ? Yellow : new Color(Paper, .65f), t.Selected);
            if (t.Selected) canvas.DrawPolyline([p + new Vector2(6, 13), p + new Vector2(11, 18), p + new Vector2(20, 7)], Ink, 3, true);
            canvas.Text(t.Text, p.X + 40, p.Y + 13, box.Size.X - 56, 21, theme.Bold, Paper.Lerp(Yellow, t.State.Sweep));
            Underline(t, Yellow);
        }
    }
}
