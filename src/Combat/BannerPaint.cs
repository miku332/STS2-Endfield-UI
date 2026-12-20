using Godot;
using static Godot.HorizontalAlignment;
using static SpireSelect.UiTheme;

namespace SpireSelect.Combat;

internal enum BannerKind { Start, Player, Enemy, Act }

internal readonly record struct BannerCaption(BannerKind Kind, string Title, int Number, bool Zh, string? ActId)
{
    public Color Backdrop => Kind == BannerKind.Act
        ? new(.075f, .078f, .078f, .966f)
        : new(.063f, .067f, .067f, .35f);
    public int TitleOutline => Kind == BannerKind.Act ? 0 : 2;

    public string Subtitle => !Zh ? "" : Kind switch
    {
        BannerKind.Start => "BATTLE START",
        BannerKind.Player when Title == "额外回合" => "EXTRA TURN",
        BannerKind.Player when Title == "玩家回合" => "PLAYER TURN",
        BannerKind.Enemy => "ENEMY TURN",
        BannerKind.Act when ActId is "OVERGROWTH" or "UNDERDOCKS" or "HIVE" or "GLORY" or "FACTORY" => ActId,
        _ => ""
    };
}

internal readonly record struct BannerLayout(Vector2 Center, float Scale)
{
    public static BannerLayout Fit(Vector2 screen, bool act) =>
        new(new(screen.X / 2, act ? screen.Y / 2 : screen.Y * 317 / 1080),
            Math.Min(screen.X / 1920, screen.Y / 1080));
}

internal static class BannerPaint
{
    private static readonly Color EnemyRed = new("ff554c");

    public static void Draw(Control c, BannerCaption caption)
    {
        bool act = caption.Kind == BannerKind.Act;
        var layout = BannerLayout.Fit(c.Size, act);
        if (layout.Scale <= 0) return;
        c.DrawSetTransform(layout.Center, 0, Vector2.One * layout.Scale);
        if (act) Chapter(c, caption, c.Size / layout.Scale);
        else Battle(c, caption);
    }

    private static void Battle(Control c, BannerCaption caption)
    {
        var accent = caption.Kind switch { BannerKind.Enemy => EnemyRed, BannerKind.Player => Yellow, _ => Paper };
        c.DrawRect(new(-434, -73, 868, 146), caption.Backdrop);
        foreach (int side in new[] { -1, 1 })
        {
            c.DrawLine(new(-434, side * 72.5f), new(434, side * 72.5f), new Color(Paper, .28f));
            c.DrawLine(new(side * 313, 0), new(side * 516, 0), new Color(Paper, .38f));
            for (int i = 0; i < 3; i++)
            {
                float x = side * (304 - 16 * i);
                c.DrawColoredPolygon([new(x, -8), new(x + 8, -8), new(x, 9), new(x - 8, 9)], accent);
            }
        }
        float width = caption.Zh ? 266 : 366;
        float left = -(126 + width) / 2;
        var badge = new Rect2(left, -46, 92, 92);
        if (caption.Kind == BannerKind.Player)
        {
            c.DrawRect(badge, Yellow);
            c.Text("TURN", left, -29, 92, 14, Shared.Label, Ink, Center);
            c.Text(caption.Number.ToString(), left + 4, 8, 84, 54, Shared.Label, Ink, Center);
        }
        else
        {
            var atlas = Shared.Banners;
            int edge = atlas.GetHeight();
            c.DrawTextureRectRegion(atlas, badge, new(caption.Kind == BannerKind.Enemy ? edge : 0, 0, edge, edge));
        }
        Title(c, caption, left + 126, width);
    }

    private static void Chapter(Control c, BannerCaption caption, Vector2 size)
    {
        c.DrawRect(new(-size.X / 2, 84 - size.Y / 2, size.X, size.Y - 84), new Color(.067f, .071f, .063f, .26f));
        c.DrawRect(new(-size.X / 2, -134, size.X, 268), caption.Backdrop);
        string number = caption.Number.ToString();
        int fontSize = 164;
        while (fontSize > 16 && Shared.Number.GetStringSize(number, fontSize: fontSize).X > 340) fontSize--;
        float digits = Shared.Number.GetStringSize(number, fontSize: fontSize).X;
        float width = Math.Clamp((caption.Zh ? Shared.Bold : Shared.Label)
            .GetStringSize(caption.Zh ? caption.Title : caption.Title.ToUpperInvariant(), fontSize: caption.Zh ? 100 : 76).X
            + (caption.Zh ? 13 * (caption.Title.Length - 1) : 0), 213, 1030);
        float left = -(80 + 24 + digits + 104 + width) / 2;
        c.DrawRect(new(left, -17, 80, 34), Yellow);
        c.Text("ACT", left, 0, 80, 23, Shared.Label, Ink, Center);
        float baseline = (Shared.Number.GetAscent(fontSize) - Shared.Number.GetDescent(fontSize)) / 2;
        c.DrawStringOutline(Shared.Number, new(left + 104, baseline), number, Left, -1, fontSize, 2, Paper);
        float divider = left + 104 + digits + 52;
        c.DrawLine(new(divider, -68), new(divider, 68), new Color(Paper, .4f));
        Title(c, caption, divider + 52, width);
    }

    private static void Title(Control c, BannerCaption caption, float x, float width)
    {
        bool chapter = caption.Kind == BannerKind.Act;
        int zhSize = chapter ? 100 : 62;
        int enSize = chapter ? 76 : 44;
        float titleY = chapter ? 17 : 14;
        if (caption.Subtitle.Length > 0)
            c.Text("// " + caption.Subtitle, x, chapter ? -56 : -34, width, chapter ? 21 : 18, Shared.Label, Paper, outline: chapter ? 0 : 1);
        else titleY = 0;
        string text = caption.Title;
        if (caption.Zh && text.Length <= 5 && text.All(ch => ch is >= '\u4e00' and <= '\u9fff'))
        {
            float step = text.Length > 1 ? (width - zhSize) / (text.Length - 1) : 0;
            if (step >= zhSize)
            {
                for (int i = 0; i < text.Length; i++)
                    c.Text(text[i].ToString(), x + step * i, titleY, zhSize, zhSize, Shared.Bold, Paper, outline: caption.TitleOutline);
                return;
            }
        }
        c.Text(caption.Zh ? text : text.ToUpperInvariant(), x, titleY, width, caption.Zh ? zhSize : enSize,
            caption.Zh ? Shared.Bold : Shared.Label, Paper, outline: caption.TitleOutline);
    }
}
