using Godot;
using MegaCrit.Sts2.Core.Rooms;
using static SpireSelect.UiTheme;

namespace SpireSelect.Modes;

internal sealed partial class BestiaryView
{
    private const HorizontalAlignment Center = HorizontalAlignment.Center;
    private static (string Zh, string English) Kind(RoomType type) => type switch
    {
        RoomType.Elite => ("精英", "ELITE"), RoomType.Boss => ("首领", "BOSS"),
        RoomType.Event => ("事件", "EVENT"), _ => ("普通", "NORMAL")
    };

    protected override void Backdrop()
    {
        var area = Page.Stage;
        canvas.DrawRect(layout.Background, Sheet);
        canvas.DrawLine(new(0, 126), new(layout.Page.Width, 126), Rule);
        canvas.CollectionStage(area);
    }

    private void PaintList()
    {
        try
        {
            float offset = -content.Position.Y / layout.Page.Scale;
            foreach (var row in rows)
            {
                var box = row.Box;
                box.Position -= new Vector2(0, offset);
                if (box.End.Y < 0 || box.Position.Y > Page.Sidebar.Size.Y + 55) continue;
                if (row.Heading)
                {
                    var kind = Kind(row.Button.Entry.roomType);
                    float top = box.Position.Y - 34;
                    art.Text(zh ? kind.Zh : kind.English, 55, top, zh ? 60 : 158, 26, theme.Bold);
                    if (zh) art.Text(kind.English, 122, top + 2, 94, 13, theme.Label, Muted);
                    RuleEnd(art, 223, 368, top);
                }
                bool selected = row == current;
                bool hot = row.Button.IsEnabled && (directional ? row.Button.HasFocus() : box.HasPoint(pointer - Page.Sidebar.Position));
                art.Cut(box, selected ? Yellow : hot ? Chip.Lerp(Yellow, .35f) : Recess);
                if (selected || hot) art.DrawRect(new(55, box.End.Y - 4, selected ? 25 : 64, 4), Ink);
                float y = box.GetCenter().Y;
                if (selected) art.DrawColoredPolygon([new(338,y), new(345,y-7), new(352,y), new(345,y+7)], Ink);
                bool portrait = portraits.GetValueOrDefault(row) != null;
                float left = portrait ? 162 : 77;
                art.Text(row.Name, left, y, 330 - left, 22, theme.Bold, row.Button.IsDiscovered ? Ink : Muted);
            }
        }
        catch (Exception e) { Fail(e); }
    }

    private static void RuleEnd(Control c, float x, float end, float y)
    {
        c.DrawLine(new(x, y), new(end - 47, y), Rule);
        for (int i = 0; i < 8; i++) c.DrawLine(new(end - 47 + i * 6, y + 4), new(end - 41 + i * 6, y - 5), Ink, 1.5f, true);
    }

    protected override void PaintContent()
    {
        canvas.CollectionHeader(zh, "怪物图鉴", "BESTIARY");
        foreach (var chapter in chapters)
        {
            var box = chapter.Tab.GetRect();
            bool here = chapter == active;
            canvas.Cut(box, here ? Yellow : !chapter.Tab.Disabled && box.HasPoint(pointer) ? Chip : Recess, 10);
            if (here) canvas.DrawRect(new(box.Position.X, box.End.Y - 4, 24, 4), Ink);
            var ink = chapter.Tab.Disabled ? Muted : Ink;
            if (zh) canvas.Text(chapter.English, box.Position.X + 5, 49, box.Size.X - 10, 12, theme.Label, ink, Center);
            canvas.Text(zh ? chapter.Name : chapter.English, box.Position.X + 5, zh ? 74 : 63, box.Size.X - 10,
                zh ? 23 : 18, zh ? theme.Bold : theme.Label, ink, Center);
        }
        if (scroll.Scrollbar.Visible)
        {
            var track = Page.Track;
            track.Position += Page.Sidebar.Position;
            canvas.ScrollTrack(track, (float)scroll.Scrollbar.Ratio, Math.Clamp(Page.Sidebar.Size.Y / height, .06f, 1));
        }
        float x = Page.Right, t = Page.Top;
        var kind = Kind(current.Button.Entry.roomType);
        canvas.Text(caption, x, t + 185, 435, 17, theme.Label, Muted);
        canvas.Text(current.Name, x, t + 237, 435, 62, theme.Bold);
        canvas.DrawRect(new(x, t + 291, 84, 33), Bar);
        canvas.Text(zh ? kind.Zh : kind.English, x + 5, t + 307, 74, 17, theme.Bold, Paper, Center);
        canvas.Text(current.Chapter.Name, x + 100, t + 307, 132, 18, theme.Bold);
        RuleEnd(canvas, x + (zh ? 163 : 240), x + 435, t + 307);
        foreach (bool showStats in new[] { false, true })
        {
            var box = Page.Mode(showStats);
            bool here = stats.Visible == showStats;
            var english = showStats ? "STATISTICS" : "ACTIONS";
            canvas.Cut(box, here ? Bar : box.HasPoint(pointer) || (directional && mode.HasFocus()) ? Yellow : Chip);
            if (zh) canvas.Text(english, box.Position.X, t + 378, 215, 11, theme.Label, here ? Paper : Ink, Center);
            canvas.Text(zh ? showStats ? "统计" : "行动" : english, box.Position.X, t + (zh ? 403 : 393), 215, 22,
                theme.Bold, here ? Paper : Ink, Center);
        }
        if (stats.Visible) PaintStats();
        else PaintActions();
    }

    private void PaintActions()
    {
        for (int i = 0; i < actions.Length; i++)
        {
            var action = actions[i];
            if (!GodotObject.IsInstanceValid(action)) continue;
            var box = Page.Move(i, actions.Length);
            float x = box.Position.X, y = box.GetCenter().Y;
            bool hot = directional ? action.HasFocus() : box.HasPoint(pointer);
            canvas.Cut(box, hot ? Yellow : Recess);
            var hint = action.GetNodeOrNull<Control>("%HotkeyIcon");
            if (hint?.IsVisibleInTree() == true) canvas.KeyHint(hint, x + 16, y - 21);
            else if (!directional)
            {
                canvas.DrawRect(new(x + 19, y - 19, 38, 38), Rule, false, 1.5f);
                canvas.Text((i + 1).ToString(), x + 19, y, 38, 21, theme.Number, Ink, Center);
            }
            bool sub = subtitles[i].Length > 0 && box.Size.Y >= 55;
            canvas.Text(action.Move.displayName, x + 82, y - (sub ? 9 : 0), 280, 22, theme.Bold);
            if (sub) canvas.Text(subtitles[i], x + 82, y + 15, 280, 11, theme.Label, Muted);
            canvas.DrawPolyline([new(x+392,y-9), new(x+406,y), new(x+392,y+9), new(x+392,y-9)], Ink, 2, true);
        }
    }

    private void PaintStats()
    {
        float x = Page.Right;
        for (int i = 0; i < filters.Length; i++)
        {
            var filter = filters[i];
            var box = Page.Filter(i, filters.Length);
            bool hot = !filter.IsLocked && (directional ? filter.HasFocus() : box.HasPoint(pointer));
            canvas.Cut(box, filter.IsSelected ? Yellow : hot ? Chip : Recess);
            if (filter.character is { } character)
            {
                var texture = character.IconTexture;
                var size = texture.GetSize() * (49f / Math.Max(texture.GetWidth(), texture.GetHeight()));
                canvas.DrawTextureRect(texture, new(box.GetCenter() - size / 2, size), false, new Color(Colors.White, filter.IsLocked ? .28f : 1));
            }
            else canvas.Text(zh ? "全部" : "ALL", box.Position.X, box.GetCenter().Y, box.Size.X, 18, theme.Bold, Ink, Center);
        }
        var selected = filters.First(f => f.IsSelected);
        float y = Page.Filter(filters.Length - 1, filters.Length).End.Y + 47;
        string[] labels = zh ? ["遭遇", "击杀", "死亡", "胜率"] : ["Encounters", "Kills", "Deaths", "Win rate"];
        string[] values = [selected.Total.ToString(), selected.kills.ToString(), selected.deaths.ToString(),
            selected.Total == 0 ? "--%" : selected.WinRate + "%"];
        for (int i = 0; i < 4; i++, y += 58)
        {
            canvas.Text(labels[i], x, y, 240, 22, theme.Bold);
            canvas.Text(values[i], x + 245, y, 190, 29, theme.Number, Ink, HorizontalAlignment.Right);
            canvas.DrawLine(new(x, y + 28), new(x + 435, y + 28), Rule);
        }
        if (selected.character != null) canvas.Paragraph(dialogue.GetParsedText(), new(x, y, 435, Page.Top + 948 - y), 19, Muted);
    }

    protected override void PaintFooterContent()
    {
        float y = layout.Page.BarTop + 52, right = layout.Page.Width - 58;
        if (directional)
        {
            canvas.KeyHint(mode.GetNodeOrNull<Control>("%HotkeyIcon"), right - 236, y - 21);
            if (stats.Visible)
            {
                canvas.KeyHint(book.GetNodeOrNull<Control>("%PageLeftIcon"), right - 540, y - 21);
                canvas.KeyHint(book.GetNodeOrNull<Control>("%PageRightIcon"), right - 488, y - 21);
                canvas.Text(zh ? "切换角色" : "Character", right - 430, y, 160, 20, theme.Body, Paper);
            }
            canvas.Text(zh ? "切换行动与统计" : "Actions / stats", right - 180, y, 180, 20, theme.Body, Paper);
            return;
        }
        canvas.BrowseHint(new(right - 365, y), zh ? "滚动浏览" : "Scroll",
            stats.Visible ? zh ? "点击切换角色" : "Select character" : zh ? "点击播放行动" : "Play action");
    }
}
