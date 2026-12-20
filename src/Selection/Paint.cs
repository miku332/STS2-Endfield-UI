using Godot;
using System.Text.RegularExpressions;
using static SpireSelect.UiTheme;

namespace SpireSelect.Selection;

internal sealed partial class SelectionView
{
    private static string Plain(RichTextLabel label) =>
        Regex.Replace(label.Text.Replace("[img]res://images/packed/sprite_fonts/star_icon.png[/img]", "★"),
            @"\[[^\]]+\]", "").Trim();

    private void PaintPaper()
    {
        paper.DrawRect(surface.Background, Sheet);
        var h = surface.FooterTop;
        paper.DrawTextureRect(theme.Tower, new Rect2(width - 1384, 0, 1384, h), false, new Color(Ink, .36f));
        if (help != null)
        {
            foreach (var (x, thickness) in new[] { (570, 90), (420, 28), (145, 124) })
            {
                float right = width - x + thickness, left = right - h * .5f;
                paper.DrawColoredPolygon([new(right - thickness, 0), new(right, 0), new(left, h),
                    new(left - thickness, h)], new Color(Ink, .055f));
            }
            if (sideParty)
            {
                // Leave a quiet background behind the roster and waiting indicator.
                float edge = surface.PartyHeader.Position.X - 8;
                paper.DrawRect(new(edge, 0, width - edge, h), Sheet);
            }
            return;
        }
        Vector2[] path = [new(288,0),new(288,97),new(225,160),new(225,212),new(278,265),
            new(278,336),new(176,438),new(176,528),new(259,611),new(259,736),new(179,816),new(179,895)];
        Vector2 At(Vector2 p) => new(width - 1417 + p.X, p.Y * h / 895);
        for (var i = 1; i < path.Length; i++)
            paper.DrawDashedLine(At(path[i - 1]), At(path[i]), new Color("888886"), 1.5f, 6);
        for (var i = 2; i < path.Length - 1; i += 2)
        {
            var p = At((path[i] + path[i + 1]) / 2);
            paper.DrawPolyline([p+new Vector2(0,-7),p+new Vector2(7,0),p+new Vector2(0,7),
                p+new Vector2(-7,0),p+new Vector2(0,-7)], Muted, 1.4f, true);
            paper.DrawRect(new Rect2(p - Vector2.One * 2, Vector2.One * 4), Muted);
        }
    }

    private void PaintControls()
    {
        if (selected == null) return;
        // Keep the text area opaque even if a custom character supplies a full-screen backdrop.
        overlay.DrawRect(surface.Info, Sheet);
        overlay.DrawSetTransform(new Vector2(0, ContentTop));
        overlay.MenuColors();
        if (help != null) PaintChallengeHeader();
        else
        {
            overlay.DrawColoredPolygon([new(82, 89), new(102, 53), new(110, 53), new(90, 89)], Ink);
            overlay.DrawColoredPolygon([new(96, 89), new(111, 62), new(115, 69), new(104, 89)], Ink);
            overlay.DrawColoredPolygon([new(110, 89), new(118, 75), new(126, 89)], Ink);
            overlay.Text("// CHARACTER SELECT", 144, 53, 284, 14, theme.Label);
            overlay.Text(zh ? "角色选择" : "Choose a character", 144, 77, 250, 27, theme.Bold);
            Line(zh ? 382 : 412, 70, 621);
        }
        float stripeEnd = sideParty || dread != null ? 407 : 621;
        for (int i = 0; i < 9; i++)
            overlay.DrawLine(new(stripeEnd - 44 + 5 * i, 74), new(stripeEnd - 40 + 5 * i, 66), Ink, 2, true);
        if (dread != null) PaintDread(dread);
        else if (panel != null) PaintCharacter(panel, selected);
        overlay.DrawSetTransform(Vector2.Zero);
        if (players.Visible && members.Count > 0) PaintParty();
        Footer();
    }

    private void PaintCharacter(CharacterPanel panel, Choice selected)
    {
        var b = selected.Button;
        var name = b.IsLocked ? "LOCKED" : b.IsRandom ? "RANDOM" :
            "THE " + b.Character.Id.Entry.Replace('_', ' ');
        var shift = 18 * MathF.Pow(1 - fade, 3);
        overlay.DrawSetTransform(new Vector2(-shift, ContentTop));
        overlay.DrawRect(new(86, 158, 34, 6), Ink);
        overlay.Text(zh ? name : "// CHARACTER", 134, 160, 488, 26, theme.Label);
        overlay.Text(panel.Title.Text, 81, 250, 544, 114, theme.Bold);
        overlay.Paragraph(Plain(panel.Description), new(86, 331, 535, 102), 22);
        Line(86, 439, 621);
        Line(86, 577, 621);
        if (help != null) overlay.DrawLine(new(317, 459), new(317, 558), Rule);
        else overlay.DrawLine(new(375, 469), new(375, 548), Rule);
        Stats(panel);
        if (!b.IsRandom)
        {
            for (int i = 0; i < 16; i++)
            {
                overlay.DrawLine(new(92 + i * 6, 714), new(98 + i * 6, 708), Rule);
                overlay.DrawLine(new(182, 625 + i * 6), new(188, 619 + i * 6), Rule);
            }
            overlay.DrawRect(new(86, 613, 96, 96), Recess);
            if (panel.Relic.Texture != null)
                overlay.DrawTextureRect(panel.Relic.Texture, new(92, 619, 84, 84), false, panel.Relic.SelfModulate);
            overlay.Text("// STARTING RELIC", 216, 616, 186, 14, theme.Label, Muted);
            if (zh) overlay.Text("起始遗物", 411, 616, 174, 16, theme.Bold, Muted);
            overlay.Text(Plain(panel.RelicTitle), 216, 649, 403, 31, theme.Bold);
            overlay.Paragraph(Plain(panel.RelicText), new(216, 677, 411, 65), 21);
        }
        overlay.DrawSetTransform(new Vector2(0, ContentTop));
        if (panel.Ascension.Visible) Ascension(panel);
        if (help == null && !players.Visible && !b.IsRandom)
        {
            var playable = choices.Where(c => c.Button.Visible && !c.Button.IsRandom).ToArray();
            overlay.Text((Array.IndexOf(playable, selected) + 1).ToString("00"), width - 245, 68, 110, 58, theme.Number, Ink, HorizontalAlignment.Right);
            overlay.Text("/  " + playable.Length.ToString("00"), width - 120, 82, 75, 24, theme.Number);
        }
        if ((b.IsRandom || b.IsLocked) && animation.GetChildCount() <= 1)
            overlay.Text("?", players.Visible ? surface.PartyPortraitX - 370 : width - 940, 425, 740, 420, theme.Number, Chip, HorizontalAlignment.Center);
    }

    private void Line(float x, float y, float end) => overlay.DrawLine(new(x, y), new(end, y), Rule);

    private void PaintChallengeHeader()
    {
        if (dread != null) overlay.DreadMark(new(84, 49), Ink);
        else overlay.BlitzMark();
        overlay.Text(dread != null ? "// DREAD MODE" : "// BLITZ MODE", 155, 51, 240, 14, theme.Label);
        overlay.Text(dread != null ? (zh ? "恐惧模式" : "Dread Mode") : (zh ? "极速模式" : "Blitz Mode"), 155, 78, 166, 29, theme.Bold);
        Line(zh ? 321 : 345, 71, sideParty || dread != null ? 407 : 621);
        if (help is not { Visible: true }) return;
        var box = HelpBox;
        float left = box.Position.X, y = box.Position.Y - ContentTop;
        bool hot = help.IsEnabled && Over(help);
        overlay.Text(zh ? "模式说明" : "Mode info", left, y + 25, 105, 21, theme.Bold, Ink, HorizontalAlignment.Right);
        overlay.Cut(new(left + 120, y, 52, 50), hot ? Yellow : Ink, 12);
        overlay.Text("?", left + 120, y + 25, 52, 32, theme.Number, hot ? Ink : Paper, HorizontalAlignment.Center);
        overlay.KeyHint(help.GetNodeOrNull<Control>("%HotkeyIcon"), left - 50, y + 4);
    }

    private void Stats(CharacterPanel panel)
    {
        overlay.DrawColoredPolygon([new(89,504),new(89,498),new(96,491),new(102,491),new(107,496),
            new(112,491),new(118,491),new(125,498),new(125,504),new(107,525)], Ink);
        overlay.DrawPolyline([new(89, 507), new(101, 507), new(104, 501), new(109, 514), new(113, 505), new(116, 507), new(125, 507)], Paper, 2, true);
        float labelY = encounters == null ? 478 : 470;
        overlay.Text(zh ? "生命" : "Health", 147, labelY, 90, 18, theme.Bold);
        if (zh) overlay.Text("HP", 196, labelY + 1, 60, 14, theme.Label, Muted);
        var health = panel.Hp.Text.Split('/');
        overlay.Text(health[0], 147, 520, 89, 52, theme.Number);
        if (health.Length > 1)
        {
            var x = 157 + Math.Min(89, theme.Number.GetStringSize(health[0], fontSize: 52).X);
            overlay.Text("/ " + health[1], x, 529, 352 - x, 32, theme.Number, Muted);
        }
        if (encounters != null)
        {
            overlay.Text(zh ? "每阶段遭遇" : "Encounters per Act", 355, 470, 245, 18, theme.Bold);
            if (zh) overlay.Text("ENCOUNTERS", 457, 471, 162, 13, theme.Label, Muted);
            overlay.Text(encounters, 355, 520, 78, 52, theme.Number);
            if (zh) overlay.Text("次", 360 + Math.Min(78, theme.Number.GetStringSize(encounters, fontSize: 52).X), 527, 52, 21, theme.Bold, Muted);
            return;
        }
        for (int i = 0; i < 3; i++)
        {
            var radius = 21 - 4 * i;
            var points = Enumerable.Range(0, 8).Select(n => new Vector2(445, 508) + Vector2.FromAngle((n + .5f) * Mathf.Pi / 4) * radius);
            overlay.DrawColoredPolygon(points.ToArray(), i == 1 ? Paper : Ink);
        }
        overlay.DrawColoredPolygon([new(445, 500), new(450, 508), new(445, 516), new(440, 508)], Paper);
        overlay.Text(zh ? "金币" : "Gold", 485, 478, 90, 18, theme.Bold);
        if (zh) overlay.Text("GOLD", 535, 479, 80, 14, theme.Label, Muted);
        overlay.Text(panel.Gold.Text, 485, 520, 133, 52, theme.Number);
    }

    private void Ascension(CharacterPanel panel)
    {
        Line(86, 745, 621);
        overlay.Text("// ASCENSION", 86, 793, 207, 14, theme.Label, Muted);
        overlay.Text(zh ? "进阶等级" : "Ascension", 86, 823, 207, 25, theme.Bold);
        var desc = Plain(panel.Difficulty).Split('\n', 2);
        var level = panel.Ascension.Ascension.ToString();
        if (blitzGuest)
        {
            // The host controls the level. Keep the synced name and number together on the right.
            float room = Math.Min(220, theme.Bold.GetStringSize(desc[0], fontSize: 21).X);
            overlay.Text(level, 621 - room - 82, 813, 68, 40, theme.Number, Ink, HorizontalAlignment.Right);
            overlay.Text(desc[0], 621 - room, 814, room, 21, theme.Bold);
            return;
        }
        overlay.Text(level, 374, 813, 52, 43, theme.Number, Ink, HorizontalAlignment.Center);
        overlay.Text(desc[0], 432, 814, 123, 21, theme.Bold);
        if (!sideParty && desc.Length > 1) overlay.Text(desc[1].Replace('\n', ' '), 86, 864, 535, 17, theme.Body, Muted);
        void Arrow(int x, int sign, bool show, bool hover)
        {
            if (!show) return;
            overlay.Cut(new(x, 786, 56, 56), hover ? Yellow : Chip);
            overlay.DrawPolyline([new(x + 28 - sign * 5, 804), new(x + 28 + sign * 5, 814), new(x + 28 - sign * 5, 824)], Ink, 3, true);
        }
        Arrow(311, -1, panel.Previous.Visible, Over(panel.Previous));
        Arrow(565, 1, panel.Next.Visible, Over(panel.Next));
        overlay.KeyHint(panel.Ascension.GetNodeOrNull<Control>("%LeftTabIcon"), 250, 793);
        overlay.KeyHint(panel.Ascension.GetNodeOrNull<Control>("%RightTabIcon"), 630, 793);
    }
}
