using Godot;
using static SpireSelect.UiTheme;

namespace SpireSelect.Modes;

internal sealed partial class ResumeView
{
    private const HorizontalAlignment Right = HorizontalAlignment.Right;
    private static readonly Color Offline = new("505452");

    protected override void Backdrop()
    {
        var page = Page;
        canvas.DrawRect(layout.Background, Sheet);
        var origin = new Vector2(layout.Left, layout.Page.Top);
        if (blitz) canvas.DrawSetTransform(new(layout.Left, 0), 0, new(1, layout.Page.BarTop / 976));
        else canvas.DrawSetTransform(origin);
        canvas.DrawTextureRect(theme.Tower, new(430, 0, 1490, 976), false, new Color(Ink, blitz ? .35f : .48f));
        // Fade the drawing at the text column without adding a panel around the stats.
        canvas.DrawRect(new(0, 0, 710, 976), Sheet);
        for (int i = 0; i < 32; i++)
            canvas.DrawRect(new(710 + i * 10, 0, 10, 976), new Color(Sheet, 1 - i / 32f));
        if (blitz) PaintSpeedLines();
        else if (!dread) canvas.Route([new(840,976), new(840,838), new(910,768), new(910,670), new(910,605),
            new(846,541), new(846,483), new(846,414), new(928,332), new(928,300), new(928,264),
            new(858,194), new(858,156), new(858,119), new(930,47), new(930,0)], .5f, [1,3,6,9,12]);
        canvas.DrawSetTransform(Vector2.Zero);
        if (viewport.Size.X > 0 && viewport.Size.Y > 0)
            canvas.DrawTextureRectRegion(viewport.GetTexture(), page.Art, page.Source(viewport.Size));
    }

    private void PaintSpeedLines()
    {
        var stripe = new Color(Ink, .052f);
        canvas.DrawColoredPolygon([new(1300,0), new(1474,0), new(986,976), new(812,976)], stripe);
        canvas.DrawColoredPolygon([new(1508,0), new(1538,0), new(1050,976), new(1020,976)], stripe);
        canvas.DrawColoredPolygon([new(1920,174), new(1920,414), new(1639,976), new(1519,976)], stripe);
        var guide = new Color(Ink, .29f);
        canvas.DrawDashedLine(new(1250,0), new(762,976), guide, 1, 7);
        canvas.DrawDashedLine(new(1892,212), new(1510,976), guide, 1, 7);
        for (int x = 986; x <= 1010; x += 12)
            canvas.DrawLine(new(x, 488), new(x - 20, 528), new Color(Ink, .48f), 3, true);
    }

    private void PaintChallengeHeader()
    {
        canvas.MenuColors();
        if (dread) canvas.DreadMark(new(84, 49), Ink);
        else canvas.BlitzMark();
        if (zh) canvas.Text(dread ? "// RESUME DREAD" : "// RESUME BLITZ", 155, 51, 220, 14, theme.Label);
        canvas.Text(dread ? (zh ? "恐惧模式读档" : "Resume Dread") : (zh ? "极速模式读档" : "Resume Blitz"), 155, zh ? 79 : 72, 202, 29, theme.Bold);
        canvas.DrawLine(new(zh ? 359 : 375, 72), new(694, 72), Rule);
        for (int x = 694; x < 750; x += 7)
            canvas.DrawLine(new(x, 77), new(x + 7, 67), Ink, 3, true);
    }

    protected override void PaintContent()
    {
        canvas.DrawSetTransform(new(layout.Left, layout.Page.Top));
        if (blitz || dread) PaintChallengeHeader();
        else canvas.MenuHeader(zh, "// RESUME MULTIPLAYER", "继续多人游戏", "Resume multiplayer", zh ? 405 : 465);
        if (english.Length > 0)
        {
            canvas.DrawRect(new(82, 170, 36, 6), Ink);
            canvas.Text(english, 134, 173, 600, 23, theme.Label);
        }
        float level = zh ? (blitz && ascension.Length == 1 ? 116 : 137) : 215;
        canvas.Text(title, 78, english.Length > 0 ? 254 : 238, 650 - level, 108, theme.Bold);
        canvas.DrawRect(new(756 - level, 241, level, 51), Ink);
        canvas.Text(zh ? "进阶" : "Ascension", 774 - level, 266, zh ? 51 : 129, 20, theme.Body, Paper);
        canvas.Text(ascension, 678, 266, 60, 30, theme.Number, Paper, Right);

        canvas.Text(zh ? "队伍成员" : "Party members", 82, 551, 350, 34, theme.Bold);
        if (zh) canvas.Text("// PARTY", 236, 558, 180, 15, theme.Label, Muted);
        canvas.Text(zh ? "已连接" : "Connected", 475, 558, 216, 18, theme.Body, Ink, Right);
        canvas.Text(connected.ToString(), 694, 555, 26, 30, theme.Number, Ink, Right);
        canvas.Text($"/ {members.Count}", 724, 558, 32, 20, theme.Number, Muted, Right);
        canvas.DrawRect(new(82, 592, 674, 3), Ink);
        canvas.DrawSetTransform(Vector2.Zero);
        PaintStats(Page.Stats);
        for (int i = 0; i < members.Count; i++) PaintMember(Page.Row(i), members[i], i == 0);
    }

    private void Icon(Texture2D texture, Vector2 center, float extent, float opacity = 1)
    {
        var size = texture.GetSize() * (extent / Math.Max(1, Math.Max(texture.GetWidth(), texture.GetHeight())));
        canvas.DrawTextureRect(texture, new(center - size / 2, size), false, new Color(Colors.White, opacity));
    }

    private void PaintStats(Rect2 area)
    {
        float x = area.Position.X, y = area.GetCenter().Y;
        canvas.DrawLine(area.Position, new(area.End.X, area.Position.Y), Rule);
        canvas.DrawLine(new(x, area.End.Y), area.End, Rule);
        if (blitz)
        {
            PaintBlitzStat(Page.BlitzHealth, heart, "生命", "Health", "HP", hp);
            PaintBlitzStat(Page.BlitzAct, null, "阶段", "Act", "ACT", act);
            PaintBlitzStat(Page.BlitzFloor, stairs, "楼层", "Floor", "FLOOR", floor);
            return;
        }
        void Stat(float left, float width, Texture2D? image, string label, string value)
        {
            if (left > 0) canvas.DrawLine(new(x + left - 28, y - 32), new(x + left - 28, y + 32), Rule);
            if (image != null)
            {
                Icon(image, new(x + left + 21, y), 42);
                left += 56;
                width -= 56;
            }
            canvas.Text(label, x + left, y - 21, width, 18, theme.Bold);
            canvas.Text(value, x + left, y + 17, width, 36, theme.Number);
        }
        Stat(0, 210, heart, zh ? "生命" : "Health", hp);
        Stat(244, 164, coin, zh ? "金币" : "Gold", gold);
        Stat(440, 92, null, zh ? "阶段" : "Act", act);
        Stat(568, 106, stairs, zh ? "楼层" : "Floor", floor);
    }

    private void PaintBlitzStat(Rect2 column, Texture2D? image, string chinese, string englishLabel, string unit, string value)
    {
        float x = column.Position.X, y = column.GetCenter().Y;
        if (x > Page.Stats.Position.X)
        {
            canvas.DrawLine(new(x, y - 35), new(x, y + 35), Rule);
            x += 43;
        }
        if (image != null)
        {
            Icon(image, new(x + 20, y), 40);
            x += 54;
        }
        float width = column.End.X - x - 8;
        canvas.Text(zh ? chinese : englishLabel, x, y - 23, width, 18, theme.Bold);
        if (zh) canvas.Text(unit, x + 45, y - 21, width - 45, 12, theme.Label, Muted);
        int slash = value.IndexOf('/');
        if (slash > 0 && slash < value.Length - 1)
        {
            string current = value[..slash], max = "/ " + value[(slash + 1)..];
            float offset = theme.Number.GetStringSize(current, fontSize: 41).X + 7;
            if (offset + theme.Number.GetStringSize(max, fontSize: 24).X <= width)
            {
                canvas.Text(current, x, y + 16, offset, 41, theme.Number);
                canvas.Text(max, x + offset, y + 22, width - offset, 24, theme.Number, Muted);
                return;
            }
        }
        canvas.Text(value, x, y + 16, width, 41, theme.Number);
    }

    private void PaintMember(Rect2 area, PartyMember member, bool local)
    {
        float x = area.Position.X, y = area.GetCenter().Y, end = area.End.X;
        if (member.Character.IconTexture is { } icon) Icon(icon, new(x + 29, y), 58, member.Connected ? 1 : .5f);
        float nameWidth = local ? 232 : 288;
        canvas.Text(member.Name, x + 78, y, nameWidth, 24, theme.Bold, member.Connected ? Ink : Offline);
        if (local)
        {
            float tag = x + 90 + Math.Min(nameWidth, theme.Bold.GetStringSize(member.Name, fontSize: 24).X);
            float width = zh ? 27 : 42;
            canvas.DrawRect(new(tag, y - 13, width, 26), Chip);
            canvas.Text(zh ? "你" : "You", tag, y, width, 15, theme.Bold, Ink, HorizontalAlignment.Center);
        }
        canvas.Text(member.Character.Title.GetFormattedText(), x + 380, y, 165, 19, theme.Body, member.Connected ? Muted : Offline);
        if (member.Connected) canvas.ReadyStatus(zh, member.Ready, end, y, compact: blitz);
        else canvas.Text(zh ? "—  未连接" : "—  Offline", end - 118, y, 118, 18, theme.Body, Offline, Right);
        canvas.DrawLine(new(x, area.End.Y), area.End, Rule);
    }

    protected override void PaintFooterContent()
    {
        var page = Page;
        float y = page.Note.GetCenter().Y;
        if (cancel.IsEnabled)
        {
            canvas.DrawAction(page.Cancel, ButtonRole.Unready, cancelState, true, zh, true);
            canvas.KeyHint(cancel.GetNodeOrNull<Control>("%HotkeyIcon"), page.Cancel.End.X + 16, y - 21);
        }
        canvas.Text(zh ? "只有参与过本局游戏的玩家才能加入。" : "Only players from this saved run can join.",
            page.Note.Position.X, y, page.Note.Size.X, 18, theme.Body, Chip);
        if (ready.IsEnabled)
        {
            canvas.Embark(page.Ready, readyState, true, zh, true);
            canvas.KeyHint(ready.GetNodeOrNull<Control>("%HotkeyIcon"), page.Ready.Position.X - 64, y - 21);
        }
        else if (cancel.IsEnabled)
            canvas.Text(zh ? "等待其他玩家…" : "Waiting for players…", page.Ready.Position.X, y, page.Ready.Size.X, 23, theme.Bold, Paper, Right);
    }
}
