using Godot;
using MegaCrit.Sts2.Core.Nodes.Relics;
using MegaCrit.Sts2.Core.Nodes.Screens.RunHistoryScreen;
using static SpireSelect.UiTheme;

namespace SpireSelect.Modes;

internal sealed partial class HistoryView
{
    private const HorizontalAlignment Center = HorizontalAlignment.Center, Right = HorizontalAlignment.Right;
    private static readonly Color Green = new("19573e");

    private static void Icon(Control c, Texture2D? texture, Vector2 center, float extent)
    {
        if (texture == null) return;
        var size = texture.GetSize() * (extent / Math.Max(1, Math.Max(texture.GetWidth(), texture.GetHeight())));
        c.DrawTextureRect(texture, new(center - size / 2, size), false);
    }

    protected override void Backdrop()
    {
        canvas.DrawRect(layout.Background, Sheet);
        canvas.DrawLine(new(0, 126), new(layout.Page.Width, 126), Rule);
        if (data == null) return;
        var stage = Page.Stage;
        canvas.DrawRect(new(0, stage.End.Y, stage.Size.X, 438), Recess);
        canvas.CollectionStage(stage);
        canvas.DrawLine(new(582, 127), new(582, layout.Page.BarTop), Rule);
        canvas.DrawLine(new(0, stage.End.Y), stage.End, Rule);
        if (portrait.Empty) Icon(canvas, data.Selected.GetNode<TextureRect>("%Icon").Texture, stage.GetCenter(), 200);
    }

    protected override void PaintContent()
    {
        var p = Page;
        canvas.CollectionHeader(zh, "历史记录", "RUN HISTORY", 361);
        foreach (var button in new[] { older, newer })
        {
            bool right = button == newer;
            var box = p.Arrow(right);
            canvas.Cut(box, hot == button && button.IsEnabled ? Yellow : Chip);
            var c = box.GetCenter();
            float x = right ? 6 : -6;
            canvas.DrawPolyline([c + new Vector2(-x,-11), c + new Vector2(x,0), c + new Vector2(-x,11)],
                button.IsEnabled && button.Visible ? Ink : Rule, 3, true);
        }
        float start = p.Arrow(false).Position.X;
        canvas.DrawLine(new(start - 34, 32), new(start - 34, 94), Rule);
        canvas.Text($"{index + 1} / {Count}", start + 62, 63, 148, 22, theme.Number, Ink, Center);
        if (data == null)
        {
            canvas.Text(zh ? "此记录无法读取，请切换其他记录" : "Unable to load this run. Select another record.",
                0, layout.Page.Height / 2, layout.Page.Width, 34, theme.Bold, Ink, Center);
            return;
        }
        var d = data;
        float modeX = 0;
        for (int i = 0; i < d.Players.Length; i++)
        {
            var player = d.Players[i];
            var box = p.Player(i, d.Players.Length);
            bool selected = player.Button == d.Selected;
            canvas.Cut(box, selected ? Yellow : hot == player.Button ? Chip.Lerp(Yellow, .45f) : Recess);
            if (selected) canvas.DrawRect(new(box.Position.X, box.End.Y - 4, 26, 4), Ink);
            bool compact = box.Size.X < 110;
            Icon(canvas, player.Icon, compact ? box.GetCenter() : box.Position + new Vector2(37, 34), 47);
            if (!compact) canvas.Text(player.Name, box.Position.X + 66, 63, box.Size.X - 78, 22, theme.Bold, Ink, Center);
            modeX = box.End.X + 30;
        }
        canvas.Text(d.Date, start - 326, 63, 255, 23, theme.Number, Ink, Right);
        float badgeWidth = d.DreadIcon == null ? 0 : d.Ascension.Length == 0 ? 54 : zh ? 146 : 176;
        float modeWidth = Math.Min(270, start - 348 - Math.Max(90, badgeWidth) - modeX);
        canvas.Text(d.Mode, modeX, 63, modeWidth, 21, theme.Bold);
        if (d.DreadIcon != null)
        {
            float x = modeX + Math.Min(modeWidth, theme.Bold.GetStringSize(d.Mode, fontSize: 21).X) + 14;
            canvas.DrawRect(new(x, 42, badgeWidth, 42), Bar);
            Icon(canvas, d.DreadIcon, new(x + 27, 63), 34);
            if (d.Ascension.Length > 0)
                canvas.Text((zh ? "连胜 " : "Streak ") + d.Ascension, x + 53, 63, badgeWidth - 62, 22, theme.Bold, Paper);
        }
        else if (d.Ascension.Length > 0)
        {
            float x = modeX + Math.Min(modeWidth, theme.Bold.GetStringSize(d.Mode, fontSize: 21).X) + 22;
            canvas.DrawLine(new(x, 52), new(x, 74), Rule);
            foreach (int y in new[] { 50, 60 })
                canvas.DrawColoredPolygon([new(x+20,y+10),new(x+29,y),new(x+38,y+10),
                    new(x+38,y+16),new(x+29,y+6),new(x+20,y+16)], Ink);
            canvas.Text(d.Ascension, x + 45, 63, 53, 25, theme.Number);
        }
        if (d.Locked) canvas.Text(zh ? "成就已锁定" : "Achievements locked", modeX, 96, 280, 15, theme.Body, Muted);
        PaintSummary(d);
        if (scroll.Scrollbar.Visible)
            canvas.ScrollTrack(p.Track, (float)scroll.Scrollbar.Ratio, Math.Clamp(p.List.Size.Y / p.Height, .06f, 1));
    }

    private void PaintOutcome()
    {
        var run = data!.Run;
        bool win = run.Win;
        string caption = win ? "VICTORY" : run.WasAbandoned ? "ABANDONED" : "DEFEAT";
        string name = win ? "胜利" : run.WasAbandoned ? "放弃" : "败北";
        float y = Page.Stage.End.Y;
        var text = win ? Ink : Paper;
        float width = zh ? 222 : 301;
        result.Cut(new(0, y - 133, width, 133), win ? Yellow : Bar, 23);
        if (zh) result.Text(caption, 56, y - 103, 162, 15, theme.Label, text);
        result.Text(zh ? name : caption, zh ? 55 : 30, y - (zh ? 53 : 66), width - 72, zh ? 62 : 43,
            zh ? theme.Bold : theme.Label, text);
    }

    private void PaintSummary(HistoryData d)
    {
        float top = Page.Stage.End.Y;
        void Value(string title, string caption, string value, float x, float y, float width, string? maximum = null)
        {
            if (zh) canvas.Text(title, x, y, 100, 21, theme.Bold);
            canvas.Text(caption, x + (zh ? 21 * title.Length + 13 : 0), y, 133, zh ? 12 : 16, theme.Label, Muted);
            float main = maximum == null ? width : Math.Min(width * .57f, theme.Number.GetStringSize(value, fontSize: 48).X + 1);
            canvas.Text(value, x, y + 54, main, 48, theme.Number);
            if (maximum != null) canvas.Text("/ " + maximum, x + main + 8, y + 60, width - main - 8, 30, theme.Number, Muted);
        }
        Value("到达层数", "FLOOR", d.Floor, 57, top + 40, 238);
        Value("用时", "TIME", d.Time, 317, top + 40, 220);
        var hp = d.Hp.Split('/', 2);
        Value("生命", "HP", hp[0], 57, top + 171, 238, hp.ElementAtOrDefault(1));
        if (d.Gold.Length != 0) Value("金币", "GOLD", d.Gold, 317, top + 171, 220);
        foreach (float y in new[] { top + 131, top + 262, top + 341 })
            canvas.DrawLine(new(57, y), new(538, y), Rule);
        for (int row = 0; row < 2; row++)
        {
            float y = top + 302 + row * 79;
            if (zh) canvas.Text(row == 0 ? "药水" : "徽章", 57, y, 55, 21, theme.Bold);
            canvas.Text(row == 0 ? "POTIONS" : "BADGES", zh ? 111 : 57, y, 96, zh ? 12 : 16, theme.Label, Muted);
            int count = row == 0 ? d.Potions.Length : d.Badges.Length;
            for (int i = 0; i < count; i++)
            {
                var box = Page.Inventory(row, i, count);
                var c = box.GetCenter();
                float size = Math.Min(box.Size.X - 3, row == 0 ? 49 : 58);
                if (hot == (row == 0 ? (Control)d.Potions[i] : d.Badges[i].Button))
                    canvas.Cut(box, Yellow);
                if (row == 1)
                {
                    Icon(canvas, d.Badges[i].Frame, c, size);
                    Icon(canvas, d.Badges[i].Image, c, size);
                }
                else if (d.Potions[i].Potion is { } potion) Icon(canvas, potion.Image.Texture, c, size);
                else for (int a = 0; a < 12; a++)
                    canvas.DrawArc(c, size * .4f, a * Mathf.Tau / 12, (a + .58f) * Mathf.Tau / 12, 6, Rule, 2, true);
            }
        }
    }

    private void Heading(string title, string english, string count, float y, string info = "")
    {
        float width = Page.List.Size.X;
        float x = 0;
        if (zh)
        {
            paper.Text(title, 0, y, 130, 29, theme.Bold);
            x = title.Length * 29 + 17;
        }
        paper.Text(english, x, y, 160, zh ? 14 : 22, theme.Label, zh ? Muted : Ink);
        x += theme.Label.GetStringSize(english, fontSize: zh ? 14 : 22).X + 21;
        float end = width - Math.Max(70, theme.Number.GetStringSize(count, fontSize: 30).X + 20);
        if (info.Length > 0) paper.Text(info, x, y, end - x, 17, theme.Body, Muted);
        else
        {
            paper.DrawLine(new(x, y), new(end - 60, y), Rule);
            for (int i = 0; i < 8; i++)
                paper.DrawLine(new(end - 60 + i * 7, y + 6), new(end - 52 + i * 7, y - 6), Ink, 2, true);
        }
        paper.Text(count, end + 6, y, width - end - 6, 30, theme.Number, Ink, Right);
    }

    private void PaintList()
    {
        var d = data!;
        var p = Page;
        float width = p.List.Size.X;
        Heading("攀登路线", "ROUTE", d.Floor, HistoryLayout.RouteTop);
        var card = hot is NDeckHistoryEntry ? d.Cards.FirstOrDefault(c => c.Button == hot) : null;
        int relicFloor = hot is NRelicBasicHolder holder && GodotObject.IsInstanceValid(holder) ?
            holder.Relic.Model.FloorAddedToDeck : -1;
        for (int r = 0; r < d.Acts.Length; r++)
        {
            var act = d.Acts[r];
            float y = p.ActY(r);
            if (r > 0) paper.DrawLine(new(0, y - 34), new(width, y - 34), Rule);
            paper.Text($"ACT {r+1:00}", 0, y - 15, 93, 11, theme.Label, Muted);
            paper.Text(act.Title, 0, y + 10, 93, 21, theme.Bold);
            if (act.Points.Length == 0) continue;
            paper.Text($"{act.Points[0].Button.FloorNum:00} – {act.Points[^1].Button.FloorNum:00} F",
                width - 116, y, 116, 16, theme.Number, Muted, Right);
            for (int i = 0; i < act.Points.Length; i++)
            {
                var point = act.Points[i];
                var box = p.Point(r, i, act.Points.Length);
                bool active = hot == point.Button || relicFloor == point.Button.FloorNum ||
                    card?.Floors.Contains(point.Button.FloorNum) == true;
                if (i > 0)
                    paper.DrawDashedLine(new(p.Point(r, i-1, act.Points.Length).End.X - 4, y),
                        new(box.Position.X + 4, y), Rule, 2, 3);
                if (active) paper.Cut(box, Yellow);
                Icon(paper, point.Icon, box.GetCenter(), Math.Min(box.Size.X, active || i == 0 || i == act.Points.Length - 1 ? 53 : 44));
                Icon(paper, point.Quest, box.Position + new Vector2(box.Size.X - 8, 8), 19);
            }
        }
        Heading("遗物", "RELICS", d.Relics.Length.ToString(), p.RelicTop, detail == 1 ? d.RelicInfo : "");
        for (int i = 0; i < d.Relics.Length; i++)
        {
            var box = p.Relic(i);
            bool active = hot == d.Relics[i];
            if (active) paper.Cut(box, Yellow);
            Icon(paper, d.Relics[i].Relic.Icon.Texture, box.GetCenter(), active ? 76 : 68);
        }
        Heading("卡牌", "DECK", d.TotalCards.ToString(), p.DeckTop, detail == 2 ? d.DeckInfo : "");
        for (int i = 0; i < d.Cards.Length; i++) PaintCard(paper, d.Cards[i], p.Card(i), hot == d.Cards[i].Button);
    }

    internal static void PaintCard(Control paper, HistoryData.Card card, Rect2 box, bool active, bool compact = false)
    {
        var theme = Shared;
        if (compact) paper.Cut(box, active ? Yellow : Recess);
        else paper.DrawRect(box, active ? Yellow : Recess);
        float x = box.Position.X, y = box.GetCenter().Y;
        if (card.Image is { } image)
        {
            var size = image.GetSize();
            var art = new Vector2(compact ? 85 : 76, box.Size.Y);
            var crop = compact ? art / Math.Max(art.X / size.X, art.Y / size.Y) : Vector2.One * Math.Min(size.X, size.Y);
            paper.DrawTextureRectRegion(image, new(box.Position, art), new((size - crop) / 2, crop));
            x += art.X;
        }
        Icon(paper, card.Enchantment, new(x - 9, y + (compact ? 18 : 21)), 27);
        x += compact ? 15 : 10;
        float width = box.End.X - x - (compact ? 17 : 8);
        if (card.Amount > 1)
        {
            string amount = "×" + card.Amount;
            float space = theme.Number.GetStringSize(amount, fontSize: 17).X + 6;
            paper.Text(amount, box.End.X - space - (compact ? 17 : 7), y, space, 17, theme.Number, Muted, Right);
            width -= space;
        }
        int plus = card.Title.LastIndexOf('+');
        bool upgraded = plus > 0 && card.Button.Card.IsUpgraded;
        string title = upgraded ? card.Title[..plus] : card.Title;
        string suffix = upgraded ? card.Title[plus..] : "";
        float extra = theme.Number.GetStringSize(suffix, fontSize: 20).X;
        int font = compact ? 21 : 19;
        while (font > 11 && theme.Bold.GetStringSize(title, fontSize: font).X + extra > width) font--;
        paper.Text(title, x, y, width - extra, font, theme.Bold);
        if (upgraded)
            paper.Text(suffix, x + Math.Min(width - extra, theme.Bold.GetStringSize(title, fontSize: font).X),
                y, extra + 1, 20, theme.Number, Green);
    }

    protected override void PaintFooterContent()
    {
        if (data == null) return;
        float y = layout.Page.BarTop + 52, right = layout.Page.Width - 58;
        if (!data.Run.Win || showQuote) canvas.Text(data.Quote, 310, y, right - 1200, 18, theme.Body, Paper);
        canvas.Text(zh ? "种子" : "SEED", right - 847, y, 58, 18, theme.Bold, Paper);
        canvas.Text(data.Run.Seed, right - 786, y, 209, 19, theme.Number, Paper);
        canvas.DrawLine(new(right - 555, y - 14), new(right - 555, y + 14), Muted);
        canvas.Text(zh ? "版本" : "BUILD", right - 525, y, 58, 18, theme.Bold, Paper);
        canvas.Text(data.Run.BuildId, right - 463, y, 136, 19, theme.Number, Paper);
        if (!directional)
        {
            canvas.BrowseHint(new(right - 346, y), zh ? "滚动浏览" : "Scroll", zh ? "切换记录" : "Switch run", true);
            return;
        }
        canvas.KeyHint(older.GetNodeOrNull<Control>("%HotkeyIcon"), right - 276, y - 21);
        canvas.KeyHint(newer.GetNodeOrNull<Control>("%HotkeyIcon"), right - 220, y - 21);
        canvas.Text(zh ? "切换记录" : "Switch run", right - 158, y, 158, 20, theme.Body, Paper, Right);
    }
}
