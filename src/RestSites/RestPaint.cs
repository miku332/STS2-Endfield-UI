using System.Text.RegularExpressions;
using Godot;
using MegaCrit.Sts2.Core.Entities.Players;
using static SpireSelect.UiTheme;

namespace SpireSelect.RestSites;

internal static class RestPaint
{
    public static void Card(Control c, Texture2D icon, string title, string label, string summary,
        bool enabled, bool focused, bool pressed, RestTarget? target, bool zh)
    {
        c.DrawSetTransform(Vector2.Zero, 0, c.Size / new Vector2(416, 160));
        var box = new Rect2(0, 0, 416, 160);
        bool active = enabled && focused;
        var color = enabled ? Ink : Muted;
        c.Cut(box.Grow(focused ? 3 : 0), active ? Yellow : focused ? Rule : CommonCardEdge, focused ? 23 : 20);
        c.Cut(box.Grow(-3), Ink, 18);
        c.Cut(box.Grow(-6), pressed ? Yellow : enabled ? Raised : Chip, 16);
        c.DrawTextureRect(icon, RestLayout.Icon(icon.GetSize()), false, new Color(Colors.White, enabled ? 1 : .42f));
        if (zh) c.Text(label, 153, 35, 238, 14, Shared.Label, active ? Ink : Muted);
        c.Text(title, 153, zh ? 65 : 52, 238, 33, Shared.Bold, color);
        c.DrawLine(new(153, 96), new(391, 96), Rule);
        if (target != null)
        {
            string amount = (target.After - target.Hp).ToString();
            string end = zh ? "点生命值" : "HP";
            float w = Shared.Number.GetStringSize(amount, fontSize: 22).X + 9;
            float x = 391 - (zh ? 78 : 32) - w - 6;
            c.Text(zh ? $"为{target.Name}回复" : $"Heal {target.Name}", 153, 121, x - 159, 19, Shared.Body);
            c.DrawRect(new(x, 105, w, 32), Yellow);
            c.Text(amount, x, 121, w, 22, Shared.Number, Ink, HorizontalAlignment.Center);
            c.Text(end, x + w + 6, 121, 391 - x - w - 6, 19, Shared.Body);
        }
        else if (!enabled || !NumberLine(c, summary, active))
        {
            if (Shared.Body.GetStringSize(summary, fontSize: 17).X > 238)
                c.Paragraph(summary, new(153, 98, 238, 49), 17, color);
            else c.Text(summary, 153, 121, 238, 19, Shared.Body, color);
        }
        if (active) c.DrawRect(new(360, 144, 31, 5), Ink);
        else for (int i = 0; i < 6; i++) c.DrawLine(new(359 + 5*i, 148), new(362 + 5*i, 144), Muted, 1, true);
        c.DrawSetTransform(Vector2.Zero);
    }

    private static bool NumberLine(Control c, string summary, bool active)
    {
        var number = Regex.Match(summary, @"\b\d+%?");
        if (!number.Success) return false;
        string before = summary[..number.Index].TrimEnd(), after = summary[(number.Index + number.Length)..].TrimStart();
        float x = 153 + Shared.Body.GetStringSize(before, fontSize: 19).X + 5;
        float width = Shared.Number.GetStringSize(number.Value, fontSize: 22).X + 8;
        float end = x + width + 5;
        if (end + Shared.Body.GetStringSize(after, fontSize: 19).X > 391) return false;
        c.Text(before, 153, 121, x - 153, 19, Shared.Body);
        if (active) c.DrawRect(new(x, 105, width, 32), Yellow);
        c.Text(number.Value, x, 121, width, 22, Shared.Number, Ink, HorizontalAlignment.Center);
        c.Text(after, end, 121, 391 - end, 19, Shared.Body);
        return true;
    }

    public static void PlayerRow(Control c, string name, Player player, Texture2D? heart, bool selected)
    {
        var hp = player.Creature;
        c.DrawRect(new(0, 0, 240, 64), new Color(Ink, .96f));
        c.DrawRect(new(0, 0, 4, 64), selected ? Yellow : Muted);
        c.Text(name, 69, 19, 162, 19, Shared.Bold, Colors.White);
        if (heart != null) c.DrawTextureRect(heart, new(69, 36, 22, 22), false);
        c.Text($"{hp.CurrentHp} / {hp.MaxHp}", 97, 47, 134, 20, Shared.Number, Paper);
    }

    public static void Target(Control c, Vector2 viewport, RestTarget target, Texture2D? heart)
    {
        var box = target.Bounds;
        foreach (int dx in new[] { -1, 1 })
        foreach (int dy in new[] { -1, 1 })
        {
            var corner = box.GetCenter() + box.Size * new Vector2(dx, dy) / 2;
            c.DrawLine(corner, corner - new Vector2(22 * dx, 0), Yellow, 4);
            c.DrawLine(corner, corner - new Vector2(0, 22 * dy), Yellow, 4);
        }
        var panel = RestLayout.Preview(viewport, box);
        c.DrawSetTransform(panel.Position);
        c.DrawRect(new(Vector2.Zero, panel.Size), new Color(Ink, .97f));
        c.DrawRect(new(0, 0, 5, 72), Yellow);
        c.Text(target.Name, 21, 25, 94, 20, Shared.Bold, Colors.White);
        c.Text(target.Character, 21, 49, 94, 14, Shared.Body, Chip);
        c.DrawLine(new(124, 14), new(124, 58), Muted);
        if (heart != null) c.DrawTextureRect(heart, new(137, 21, 30, 30), false);
        c.Text(target.Hp.ToString(), 171, 36, 46, 24, Shared.Number, Paper, HorizontalAlignment.Center);
        c.DrawLine(new(222, 36), new(248, 36), Paper, 2.5f, true);
        c.DrawPolyline([new(240, 28), new(248, 36), new(240, 44)], Paper, 2.5f, true);
        c.DrawRect(new(257, 20, 50, 32), Yellow);
        c.Text(target.After.ToString(), 257, 36, 50, 25, Shared.Number, Ink, HorizontalAlignment.Center);
        c.Text($"/ {target.Max}", 313, 36, 48, 19, Shared.Number, Chip);
        c.DrawSetTransform(Vector2.Zero);
    }
}
