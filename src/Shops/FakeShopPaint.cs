using Godot;
using static SpireSelect.UiTheme;
using static SpireSelect.Shops.FakeShopLayout;

namespace SpireSelect.Shops;

internal static partial class ShopPaint
{
    public static void EventShelf(Control c, string title, bool zh)
    {
        Hatch(c, 104, 203, 6);
        if (zh) c.Text("THE MERCHANT???", 164, 203, 390, 16, Shared.Label, PageText);
        c.Text(title, 104, 261, 466, zh ? 68 : 54, zh ? Shared.Bold : Shared.Label, PageText);
        Category(c, (int)Left, 223, (int)(Left + Width), "遗物", "RELICS", zh);
        RuleLine(c, 269, 1854, 1009);

        var shade = new Color(PageText, .048f);
        for (float x = 210; x <= 576; x += 10)
        {
            float bottom = Math.Min(447, (x - 72) / .7f);
            c.DrawLine(new(x, 374), new(x - bottom * .7f, 374 + bottom), shade, 4, true);
        }
        for (float y = 390; y <= 632; y += 14.3f)
            c.DrawLine(new(576, y), new(576 - (821 - y) * .7f, 821), shade, 4, true);

        c.DrawLine(new(Left, 594), new(Left + Width, 594), PageRule);
        for (int i = 1; i < Columns; i++)
        {
            float x = Left + i * ColumnWidth;
            c.DrawLine(new(x, 293), new(x, 563), PageRule);
            c.DrawLine(new(x, 625), new(x, 895), PageRule);
            c.DrawLine(new(x - 9, 594), new(x + 9, 594), PageText);
            c.DrawLine(new(x, 585), new(x, 603), PageText);
        }
    }

    public static void EventRelic(Control c, ShopItem item, Texture2D gold, bool zh)
    {
        var p = Anchor(item.Index);
        var box = Area(item.Index);
        bool live = item.Stocked;
        if (!live && item.Icon is { } icon)
            c.DrawTextureRect(icon, new(p - Vector2.One * (IconSize / 2), Vector2.One * IconSize), false, new Color(Colors.White, .23f));
        c.Text(item.Name, box.Position.X, p.Y + 107, box.Size.X, 27, Shared.Bold, live ? PageText : PageMuted, HorizontalAlignment.Center);
        float y = p.Y + 159;
        if (!live)
        {
            c.Text(zh ? "已售罄" : "SOLD OUT", box.Position.X, y, box.Size.X, 20, Shared.Bold, PageMuted, HorizontalAlignment.Center);
            return;
        }
        if (item.Hot) c.Cut(new(p.X - 78, y - 26, 156, 52), Yellow, 12);
        Price(c, item, gold, p.X, y, zh, item.Hot);
    }

    public static void EventSpeech(Control c, string text, float alpha)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        const TextServer.LineBreakFlag breaks = TextServer.LineBreakFlag.WordBound | TextServer.LineBreakFlag.Adaptive;
        var font = Shared.Body;
        int size = 24;
        float Height() => font.GetMultilineStringSize(text, HorizontalAlignment.Center, 424, size, -1, breaks).Y;
        while (size > 13 && Height() > 86) size--;
        float height = Height();
        c.Cut(new(96, 788, 456, Math.Max(98, height + 68)), new Color(Bar, alpha), 12);
        c.DrawMultilineString(font, new(112, 830 + font.GetAscent(size)), text, HorizontalAlignment.Center, 424, size, -1,
            new Color(Paper, alpha), breaks);
    }
}
