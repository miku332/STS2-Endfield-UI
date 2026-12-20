using Godot;
using System.Globalization;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Screens.DailyRun;
using MegaCrit.Sts2.Core.Localization;
using static SpireSelect.UiTheme;

namespace SpireSelect.Modes;

internal sealed partial class DailyView
{
    private const HorizontalAlignment Center = HorizontalAlignment.Center, Right = HorizontalAlignment.Right;
    private readonly FontVariation timerFont = (FontVariation)Shared.Number.Duplicate();
    private readonly LocTable? english = AccessTools.Field(typeof(LocTable), "_fallback")?
        .GetValue(LocManager.Instance.GetTable("characters")) as LocTable;

    protected override void Backdrop()
    {
        canvas.DrawRect(layout.Background, Sheet);
        var stage = Page.Stage;
        canvas.DrawRect(stage, Recess);
        var src = theme.Tower.GetSize();
        canvas.DrawTextureRectRegion(theme.Tower, stage, new(src * .19f, stage.Size * (src.X / 1280)),
            new Color(Ink, .27f));
        var p = stage.Position;
        for (int i = 0; i < 2; i++)
        {
            var corner = p + new Vector2(25, i == 0 ? 30 : 358);
            canvas.DrawPolyline([corner + new Vector2(24, 0), corner, corner + new Vector2(0, i == 0 ? 24 : -24)], Rule, 2);
            var line = p + new Vector2(0, i == 0 ? 81 : 320);
            canvas.DrawDashedLine(line, line + new Vector2(862, 0), Rule, 1, 5);
        }
        if (showTeam) canvas.DrawRect(Page.Team, Sheet);
        else if (hero != null)
        {
            var middle = Page.PortraitCenter;
            canvas.DrawArc(middle, 186, 0, Mathf.Tau, 160, Rule, 1, true);
            if (portrait.Empty && hero.IconTexture is { } icon)
                canvas.DrawTextureRect(icon, new(middle - new Vector2(110, 110), new(220, 220)), false);
        }
        canvas.DrawRect(new(p, new(862, 4)), Ink);
        canvas.DrawRect(new(Page.Table.Position.X, p.Y, 830, 4), Ink);
    }

    protected override void PaintContent()
    {
        canvas.DrawSetTransform(new(layout.Left, layout.Page.Top));
        if (saved != null)
            canvas.MenuHeader(zh, "// DAILY CHALLENGE", "继续每日挑战", "Resume Daily Challenge", zh ? 416 : 540);
        else
            canvas.MenuHeader(zh, "// DAILY CHALLENGE", "每日挑战", "Daily Challenge", zh ? 364 : 415);
        var today = date.GetParsedText().Trim();
        if (saved?.Run.DailyTime is { } savedDate)
            today = savedDate.ToString("yyyy.MM.dd", CultureInfo.InvariantCulture);
        else if (DateTime.TryParseExact(today, NDailyRunScreen.dateFormat,
            CultureInfo.CurrentCulture, DateTimeStyles.AllowWhiteSpaces, out var parsed))
            today = parsed.ToString("yyyy.MM.dd", CultureInfo.InvariantCulture);
        const float right = 1838;
        string label = zh ? "剩余时间" : "Time left";
        float labelWidth = Mathf.Ceil(theme.Body.GetStringSize(label, fontSize: 20).X);
        float timerWidth = Mathf.Ceil(timerFont.GetStringSize("00:00:00", fontSize: 43).X) + 1;
        float labelX = right - timerWidth - 18 - labelWidth;
        float divider = labelX - 76;
        canvas.Text(today, (time == null ? right : divider - 39) - 414, 66, 414, 34, today.Any(c => c > 127) ? theme.Bold : theme.Number, Ink, Right);
        if (hero != null && time != null)
        {
            canvas.DrawLine(new(divider, 50), new(divider, 82), Rule);
            float clock = labelX - 26;
            canvas.DrawArc(new(clock, 66), 12, 0, Mathf.Tau, 36, Ink, 2, true);
            canvas.DrawPolyline([new(clock,58), new(clock,66), new(clock+6,70)], Ink, 2, true);
            canvas.Text(label, labelX, 66, labelWidth, 20, theme.Body, Muted);
            var remaining = time.GetParsedText().Trim();
            if (remaining.Length >= 8) canvas.Text(remaining[^8..], right - timerWidth, 66, timerWidth, 43, timerFont, Ink, Right);
        }
        canvas.DrawSetTransform(Vector2.Zero);
        PaintChallenge();
        if (members.Count > 0) PaintParty();
        PaintLeaderboard();
    }

    private void PaintChallenge()
    {
        var box = Page.Stage;
        float x = box.Position.X, y = box.Position.Y;
        canvas.Text(zh ? "每日特效" : "Modifiers", x, y + 430, 306, 34, theme.Bold);
        if (zh) canvas.Text("// MODIFIERS", x + 157, y + 435, 415, 15, theme.Label, Muted);
        for (int i = 0; i < 13; i++) canvas.DrawLine(new(x+782+i*6,y+439), new(x+790+i*6,y+426), Ink, 2, true);
        canvas.DrawRect(new(x, y + 469, 862, 3), Ink);
        if (hero == null)
        {
            canvas.Text(zh ? "正在加载挑战…" : "Loading challenge…", x, y + 193, 862, 30, theme.Bold, Muted, Center);
            return;
        }
        for (int i = 0; i < effects.Length; i++)
        {
            var area = Page.Effect(i);
            var effect = effects[i];
            if (effect.Icon.Texture is { } icon)
            {
                var size = icon.GetSize() * (78f / Math.Max(1, Math.Max(icon.GetWidth(), icon.GetHeight())));
                canvas.DrawTextureRect(icon, new(area.Position + new Vector2(47, 54) - size / 2, size), false);
            }
            string line = effect.Text.GetParsedText().Trim();
            int separator = line.IndexOfAny(['：', ':']);
            if (separator > 0) canvas.Text(line[..separator], x + 112, area.Position.Y + 32, 738, 27, theme.Bold);
            canvas.Paragraph(line[(separator + 1)..].Trim(), new(x + 112, area.Position.Y + (separator > 0 ? 52 : 20), 738, 55), 21, Muted);
            canvas.DrawLine(new(x, area.End.Y), area.End, Rule);
        }
    }

    private void PaintCaption()
    {
        if (hero == null) return;
        float x = Page.Stage.Position.X, y = Page.Stage.Position.Y;
        float room = showTeam ? 258 : 318;
        var title = hero.Title;
        if (zh && english?.HasEntry(title.LocEntryKey) == true)
        {
            caption.DrawRect(new(x + 47, y + 116, 34, 6), Ink);
            caption.Text(english.GetRawText(title.LocEntryKey).ToUpperInvariant(), x + 94, y + 119, room - 47, 19, theme.Label);
        }
        caption.Text(title.GetFormattedText(), x + 47, y + 182, room, 76, theme.Bold);
        float w = zh ? 135 : 215;
        caption.DrawRect(new(x + 47, y + 251, w, 49), Ink);
        caption.Text(zh ? "进阶" : "Ascension", x + 65, y + 275, w - 87, 21, theme.Body, Paper);
        caption.Text(ascension.ToString("00"), x + w - 21, y + 275, 52, 30, theme.Number, Paper, Right);
    }

    private void PaintLeaderboard()
    {
        var table = Page.Table;
        float x = table.Position.X, y = Page.Day.GetCenter().Y;
        canvas.Text(zh ? "排行榜" : "Leaderboard", x, y, 290, 34, theme.Bold);
        if (zh) canvas.Text("// LEADERBOARD", x + 119, y + 4, 179, 14, theme.Label, Muted);
        if (day.Visible)
        {
            if (directional && day.HasFocus()) canvas.DrawRect(Page.Day, Yellow);
            canvas.Text(dayLabel.Text, Page.Day.Position.X + 52, y, 202, 19, theme.Body, Ink, Center);
        }
        // The game hides the native tickbox during a request. Keep its current value visible.
        var toggle = Page.Global;
        bool enabled = GlobalEnabled;
        var ink = enabled ? Ink : Muted;
        if (enabled && hot == global) canvas.Cut(toggle, Yellow);
        var check = new Vector2(toggle.Position.X + (zh ? 67 : 26), y);
        canvas.CheckBoxFrame(new(check - new Vector2(14, 14), new(28, 28)), ink, global.IsTicked);
        if (global.IsTicked) canvas.Check(check, Paper);
        canvas.Text(zh ? "全球排名" : "Global ranking", check.X + 27, y, toggle.End.X - check.X - 33, 21, theme.Bold, ink);
        for (int i = 0; i < arrows.Length; i++)
        {
            var arrow = arrows[i];
            if (!arrow.IsVisibleInTree()) continue;
            var box = ArrowBox(i);
            var c = box.GetCenter();
            int d = i % 2 == 0 ? -1 : 1;
            canvas.Cut(box, hot == arrow ? Yellow : arrow.IsEnabled ? Chip : Recess);
            canvas.DrawPolyline([c + new Vector2(-4*d,-9), c + new Vector2(5*d,0), c + new Vector2(-4*d,9)],
                arrow.IsEnabled ? Ink : Rule, 3, true);
        }
        canvas.DrawRect(table, Bar);
        float mid = table.GetCenter().Y;
        canvas.Text(zh ? "排名" : "Rank", x, mid, 106, 19, theme.Bold, Paper, Center);
        canvas.Text(zh ? "玩家" : "Player", x + 124, mid, 300, 19, theme.Bold, Paper);
        canvas.Text(zh ? "楼层" : "Floor", x + 443, mid, 128, 19, theme.Bold, Paper, Center);
        canvas.Text(zh ? "徽章" : "Badges", x + 571, mid, 115, 19, theme.Bold, Paper, Center);
        canvas.Text(zh ? "用时" : "Time", x + 686, mid, 113, 19, theme.Bold, Paper, Right);
        if (fetching.Visible || rows.Count == 0)
        {
            string status = fetching.Visible ? fetching.GetParsedText() : noFriends.Visible ? noFriends.Text : empty.Visible ? empty.Text : "";
            if (string.IsNullOrWhiteSpace(status)) status = hero == null ? "…" : zh ? "暂无排名" : "No scores";
            var lines = status.Split('\n');
            for (int i = 0; i < lines.Length; i++)
                canvas.Text(lines[i], x + 20, mid + 295 + (i - (lines.Length - 1) * .5f) * 40, 790, 23, theme.Body, Muted, Center);
            return;
        }
        for (int i = 0; i < rows.Count; i++)
        {
            var box = Page.Row(i);
            var row = rows[i];
            float cy = box.GetCenter().Y;
            if (row.Local || i % 2 == 0) canvas.DrawRect(box, row.Local ? Yellow : Raised);
            canvas.Text(row.Rank.PadLeft(2, '0'), x + 7, cy, 92, 25, theme.Number, Ink, Center);
            canvas.Text(row.Name, x + 124, cy, 305, 22, theme.Body);
            canvas.Text(row.Floor, x + 443, cy, row.Won ? 105 : 128, 25, theme.Number, Ink, Center);
            if (row.Won) canvas.DrawPolyline([new(x+518,cy), new(x+523,cy+5), new(x+534,cy-6)], Muted, 2, true);
            canvas.Text(row.Badges, x + 571, cy, 115, 25, theme.Number, Ink, Center);
            canvas.Text(row.Time, x + 686, cy, 113, 25, theme.Number, Ink, Right);
            bool last = i == rows.Count - 1;
            canvas.DrawLine(new(x, box.End.Y), box.End, last ? Ink : Rule, last ? 2 : 1);
        }
        if (arrows[2].Visible || arrows[3].Visible)
            canvas.Text($"{rows[0].Rank.PadLeft(2,'0')} – {rows[^1].Rank.PadLeft(2,'0')}", x + 328,
                Page.PageArrow(false).GetCenter().Y, 174, 22, theme.Number, Ink, Center);
    }

    protected override void PaintFooterContent()
    {
        float y = layout.Page.BarTop + 52;
        if (unready.IsEnabled)
        {
            canvas.DrawAction(Page.Unready, ButtonRole.Unready, cancelState, true, zh, true);
            canvas.KeyHint(unready.GetNodeOrNull<Control>("%HotkeyIcon"), Page.Unready.End.X + 16, y - 21);
        }
        var note = disclaimer?.Text.TrimStart('*', ' ') ??
            (zh ? "仅本局存档中的玩家可以加入。" : "Only players from this save can join.");
        canvas.Text(note, layout.Left + 365, y, 980, 18, theme.Body, new Color("ccccca"));
        var box = Page.Start;
        if (waiting.Visible)
        {
            canvas.Text(zh ? "等待其他玩家…" : waitLabel.Text, box.Position.X, y, box.Size.X, 23, theme.Bold, Paper, Right);
            return;
        }
        canvas.Embark(box, startState, start.IsEnabled, zh, showTeam);
        canvas.KeyHint(start.GetNodeOrNull<Control>("%HotkeyIcon"), box.Position.X - 64, y - 21);
    }
}
