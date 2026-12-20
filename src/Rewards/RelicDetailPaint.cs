using Godot;
using static SpireSelect.UiTheme;

namespace SpireSelect.Rewards;

internal static class RelicDetailPaint
{
    private const HorizontalAlignment Center = HorizontalAlignment.Center, Right = HorizontalAlignment.Right;

    public static void Panel(Control c, bool zh, int index, int count, bool directional, bool below)
    {
        c.DrawRect(new(Vector2.Zero, RelicDetailLayout.Size), Sheet);
        for (int i = 0; i < 3; i++)
            c.DrawLine(new(3 + i * 11, -27), new(15 + i * 11, -50), Yellow, 6, true);
        if (zh) c.Text("遗物详情", 52, -39, 129, 30, Shared.Bold, Colors.White);
        c.Text("RELIC INSPECTION", zh ? 190 : 52, -37, zh ? 218 : 365, zh ? 15 : 24, Shared.Label, Paper);
        string suffix = "/ " + count;
        float w = Shared.Number.GetStringSize(suffix, fontSize: 23).X + 4;
        c.Text(suffix, 930 - w, -34, w, 23, Shared.Number, Chip, Right);
        c.Text((index + 1).ToString(), 812 - w, -39, 108, 35, Shared.Number, Colors.White, Right);
        c.DrawLine(new(432, -37), new(803 - w, -37), new Color(Paper, .35f));
        if (directional) return;
        float y = below ? 466 : 451;
        string hint = zh ? "点击空白处关闭" : "Click outside to close";
        float width = Shared.Body.GetStringSize(hint, fontSize: 20).X + 4;
        float x = (930 - width - 31) / 2;
        c.DrawArc(new(x+10,y-5), 9, Mathf.Pi, Mathf.Tau, 18, Chip, 2, true);
        c.DrawArc(new(x+10,y+5), 9, 0, Mathf.Pi, 18, Chip, 2, true);
        c.DrawLine(new(x+1,y-5), new(x+1,y+5), Chip, 2, true);
        c.DrawLine(new(x+19,y-5), new(x+19,y+5), Chip, 2, true);
        c.DrawRect(new(x+4,y-8,5,7), Chip);
        c.Text(hint, x+31, y, width, 20, Shared.Body, Chip);
    }

    public static void Content(Control c, Texture2D icon, Color tint, string title, string caption,
        string rarity, Color color, string note)
    {
        c.DrawRect(new(0, 0, 354, 404), new Color("e3e4df"));
        c.DrawLine(new(354, 0), new(354, 404), CommonCardEdge);
        var center = new Vector2(177, 202);
        var grid = new Color(Ink, .04f);
        for (int x = 2; x < 354; x += 25) c.DrawLine(new(x,0), new(x,404), grid);
        for (int y = 2; y < 404; y += 25) c.DrawLine(new(0,y), new(354,y), grid);
        foreach (int radius in new[] { 104, 123 }) c.DrawArc(center, radius, 0, Mathf.Tau, 128, Rule, 1, true);
        for (int i = 0; i < 128; i++)
        {
            var ray = Vector2.Right.Rotated(i * Mathf.Tau / 128);
            bool major = i % 32 == 0;
            c.DrawLine(center + ray * (major ? 99 : 129), center + ray * (major ? 147 : 135), new Color("959790"), 1, true);
        }
        foreach (int dx in new[] { -1, 1 }) foreach (int dy in new[] { -1, 1 })
        {
            var corner = center + new Vector2(138 * dx, 138 * dy);
            c.DrawPolyline([corner - new Vector2(22 * dx, 0), corner, corner - new Vector2(0, 22 * dy)], Muted, 2, true);
        }
        var image = icon.GetSize();
        image *= 202 / Math.Max(1, Math.Max(image.X, image.Y));
        c.DrawTextureRect(icon, new(center - image / 2, image), false, tint);
        float badge = 0;
        if (rarity.Length > 0)
        {
            badge = Math.Min(205, Shared.Bold.GetStringSize(rarity, fontSize: 18).X + 26);
            c.DrawRect(new(882 - badge, 49, badge, 34), Ink);
            c.Text(rarity, 892 - badge, 66, badge - 20, 18, Shared.Bold, color, Center);
        }
        c.Text(caption, 402, 66, 460 - badge, 16, Shared.Label, Muted);
        c.Text(title, 402, 121, 480, 56, Shared.Bold);
        c.DrawLine(new(402, 183), new(882, 183), Rule);
        c.DrawRect(new(402, 181, 58, 5), Ink);
        for (int i = 0; i < 8; i++) c.DrawLine(new(833+i*6,177), new(840+i*6,167), Muted, 1.5f, true);
        if (note.Length == 0) return;
        float height = Shared.Body.GetStringSize(note, fontSize: 20).X > 461 ? 56 : 30;
        c.DrawRect(new(402, 362 - height, 3, height), Rule);
        c.Paragraph(note, new(420, 362 - height, 462, height), 20, new Color("666963"));
    }

    public static void Arrow(Control c, bool next, bool hot)
    {
        if (!next) c.DrawSetTransform(new(72,0), 0, new(-1,1));
        c.Cut(new(Vector2.Zero, RelicDetailLayout.Button), hot ? Yellow : new Color(Colors.White, .14f), 13);
        c.DrawPolyline([new(27,27), new(44,44), new(27,61)], hot ? Ink : Paper, 3, true);
        c.DrawSetTransform(Vector2.Zero);
    }
}
