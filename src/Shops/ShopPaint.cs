using Godot;
using static SpireSelect.UiTheme;
using static Godot.HorizontalAlignment;

namespace SpireSelect.Shops;

internal static partial class ShopPaint
{
    private static readonly Color LowGoldOnYellow = new("962820");

    public static void Background(Control c, ShopLayout layout)
    {
        const int bleed = 120;
        var size = c.Size + Vector2.One * bleed;
        c.DrawRect(new(-bleed, -bleed, size.X + bleed, size.Y + bleed), PageBase);
        for (int x = -96; x < size.X; x += 32) c.DrawLine(new(x, -bleed), new(x, size.Y), PageGrid);
        for (int y = -108; y < size.Y; y += 32) c.DrawLine(new(-bleed, y), new(size.X, y), PageGrid);
        c.DrawSetTransform(layout.Origin, 0, Vector2.One * layout.Scale);
    }

    public static void Shelf(Control c, ShopLayout layout, bool zh)
    {
        // Centre the heading on the viewport, even when the shelf makes room for Back.
        c.DrawSetTransform(new(c.Size.X / 2 - 960 * layout.Scale, layout.Origin.Y), 0, Vector2.One * layout.Scale);
        if (zh) c.Text("MERCHANT", 860, 119, 200, 15, Shared.Label, PageText, Center);
        c.Text(zh ? "商店" : "Shop", 840, zh ? 159 : 151, 240, 51, Shared.Bold, PageText, Center);
        RuleLine(c, 745, 870, 158);
        c.DrawLine(new(1050, 158), new(1175, 158), PageRule);
        Hatch(c, 1050, 158, 5);
        c.DrawSetTransform(layout.Origin, 0, Vector2.One * layout.Scale);
        Category(c, 66, 223, 1311, "角色牌", "CHARACTER CARDS", zh);
        Category(c, 1374, 223, 1854, "无色牌", "COLORLESS", zh);
        Category(c, 66, 693, 657, "遗物", "RELICS", zh);
        Category(c, 720, 693, 1311, "药水", "POTIONS", zh);
        Category(c, 1374, 693, 1854, "服务", "SERVICE", zh);
        RuleLine(c, 66, 1854, 1009);
    }

    private static void Category(Control c, int x, int y, int end, string title, string english, bool zh)
    {
        int width = title.Length * 31;
        if (zh)
        {
            c.Text(title, x, y, width, 29, Shared.Bold, PageText);
            x += width + 14;
        }
        int size = zh ? 15 : 23;
        width = (int)Math.Ceiling(Shared.Label.GetStringSize(english, fontSize: size).X) + 2;
        c.Text(english, x, y + (zh ? 3 : 0), width, size, Shared.Label, PageText);
        RuleLine(c, x + width + 18, end, y);
    }

    private static void RuleLine(Control c, int x, int end, int y)
    {
        c.DrawLine(new(x, y), new(end - 42, y), PageRule);
        Hatch(c, end - 42, y, 6);
    }

    private static void Hatch(Control c, int x, int y, int count)
    {
        for (int i = 0; i < count; i++, x += 7) c.DrawLine(new(x, y + 6), new(x + 8, y - 6), PageText, 2, true);
    }

    public static void Product(Control c, ShopItem item, Texture2D gold, string service, bool zh)
    {
        var box = ShopLayout.Area(item.Index);
        float x = box.Position.X, center = box.GetCenter().X;
        bool live = item.Stocked, hot = live && item.Hot;
        string sold = zh ? "已售罄" : "SOLD OUT";
        if (item.Index == 13)
        {
            if (hot) c.Cut(box.Grow(5), Yellow, 22);
            c.Cut(box, CommonCardEdge, 19);
            c.Cut(box.Grow(-3), Ink, 17.25f);
            c.Cut(box.Grow(-6), PageBase, 15.75f);
            for (int i = 0; i < 6; i++)
            {
                var start = box.End - new Vector2(54 - i * 5.25f, 9);
                c.DrawLine(start, start + new Vector2(3.75f, -5.25f), new Color(PageText, .4f), 1, true);
            }
            c.Text(service, x + 193, 777, 265, 28, Shared.Bold, PageText);
            c.Text(zh ? "从你的牌组中移除一张牌。" : "Remove a card from your deck.",
                x + 193, 820, 265, 19, Shared.Body, PageMuted);
            c.DrawLine(new(x + 193, 849), new(x + 426, 849), PageRule, 2);
            if (live) Price(c, item, gold, x + 193, 880, zh, highlighted: false, service: true);
            else c.Text(zh ? "不可用" : "Unavailable", x + 193, 880, 225, 22, Shared.Bold, PageMuted);
            return;
        }
        if (item.Index < ShopLayout.Columns)
        {
            if (!live)
            {
                c.Cut(new(x, 261, 225, 316), new Color(PageText, .045f), 18);
                c.Text(sold, x, 419, 225, 23, Shared.Bold, PageMuted, Center);
                return;
            }
            if (hot || item.Sale)
            {
                c.Cut(new Rect2(x, 261, 225, 316.5f).Grow(hot ? 5 : 3), Yellow, 21);
                c.Cut(new(x, 587, 225, 47), Yellow);
            }
            Price(c, item, gold, center, 610, zh, hot || item.Sale);
            return;
        }
        if (hot) c.Cut(new(x, 882, 177, 42), Yellow);
        if (!live && item.Icon is { } icon)
            c.DrawTextureRect(icon, new(center - 56, 731, 112, 112), false, new Color(Colors.White, .23f));
        c.Text(item.Name, x, 866, box.Size.X, 22, Shared.Bold, live ? PageText : PageMuted, Center);
        if (live) Price(c, item, gold, center, 905, zh, hot);
        else c.Text(sold, x, 905, box.Size.X, 19, Shared.Bold, PageMuted, Center);
    }

    internal static Color PriceColor(bool poor, bool highlighted) => highlighted
        ? (poor ? LowGoldOnYellow : Ink)
        : (poor ? LowGold : PageText);

    private static void Price(Control c, ShopItem item, Texture2D gold, float x, float y, bool zh,
        bool highlighted, bool service = false)
    {
        var color = highlighted ? Ink : PageText;
        string price = item.Price;
        int size = item.Index < ShopLayout.Columns ? 30 : 28;
        float width = Math.Min(item.Sale ? 92 : 132, Shared.Number.GetStringSize(price, fontSize: size).X + 2);
        if (!service) x -= (width + 40 + (item.Sale ? 68 : 0)) / 2;
        if (item.Sale)
        {
            c.Text(zh ? "半价" : "-50%", x, y, 50, 20, Shared.Bold, color);
            c.DrawLine(new(x + 54, y - 11), new(x + 54, y + 11), new Color(color, .4f));
            x += 68;
        }
        c.DrawTextureRect(gold, new(x, y - 16, 32, 32), false);
        c.Text(price, x + 40, y, width, size, Shared.Number, PriceColor(item.Poor, highlighted));
    }

    public static void Speech(Control c, string text, float alpha)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        c.Cut(new(496, 967, 928, 82), new Color(Bar, alpha), 16);
        c.Text(text.Replace('\n', ' '), 520, 1008, 880, 23, Shared.Body, new Color(Paper, alpha), Center);
    }
}
