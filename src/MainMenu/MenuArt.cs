using Godot;
using static SpireSelect.UiTheme;

namespace SpireSelect.MainMenu;

internal sealed partial class MenuView
{
    private void Backdrop()
    {
        float w = layout.Width, h = layout.Height;
        // Cover the original menu through the last frames of the native screen shake.
        canvas.DrawRect(new Rect2(0, 0, w, h).Grow(24 / layout.Scale), PageBase);
        var extra = w - 1920;
        var tower = 1370 + extra * .75f;
        var scale = Math.Max(1, layout.BarTop / 1160);
        // Mirror the left 67% of the shared section drawing, ending at the broken bridge.
        canvas.DrawSetTransformMatrix(new Transform2D(new(-scale, 0), new(0, scale), new(tower + 390 * scale, 0)));
        canvas.DrawTextureRectRegion(theme.Tower, new(0, 0, 1740 * .67f, 1160),
            new(0, 0, 1536 * .67f, 1024), new Color(PageText, ThemePreference.IsLight ? 1 : .86f));
        canvas.DrawSetTransform(new Vector2(extra * .75f, 0), 0, new(1, scale));
        var faint = new Color(PageText, ThemePreference.IsLight ? .16f : .12f);
        Line(889, 365, 1920 + extra, 365, faint);
        Line(1370, 0, 1370, 1160, faint);
        Line(789, 812, 1920 + extra, 812, faint);
        Line(1666, 171, 1666, 1160, faint);
        Line(1074, 0, 1074, 765, faint);
        canvas.Flock(Birds, dark: true);
        canvas.DrawSetTransform(new Vector2(extra * .48f, 0), 0, new(1, scale));
        canvas.Route([new(751,886),new(751,785),new(860,676),new(860,558),new(806,504),
            new(806,369),new(925,250),new(925,159),new(1024,60),new(1024,0)], .8f, [1, 3, 5, 6, 8], dark: true);
        canvas.Route([new(860, 676), new(940, 596), new(940, 499), new(1036, 403), new(1036, 311), new(1086, 261)], .26f, [2], dark: true);
        canvas.Route([new(806, 369), new(806, 206), new(854, 158), new(854, 0)], .26f, [2], dark: true);
        canvas.DrawSetTransform(Vector2.Zero);
        canvas.DrawRect(new Rect2(-24, layout.BarTop, w + 48, 104 + 24 / layout.Scale), Bar);
    }

    private static readonly (int X, int Y, float Size, int Angle)[] Birds =
    [
        (919,354,1.2f,-14), (983,305,.6f,14), (948,398,.52f,-30), (884,380,.54f,-15),
        (1723,286,1.4f,10), (1791,269,.87f,-8), (1771,324,.62f,15), (1841,240,.46f,27)
    ];

    private void Heading()
    {
        canvas.DrawSetTransform(new(layout.Inset, 0));
        canvas.MenuHeader(zh, "// MAIN MENU", "主菜单", "Main menu", zh ? 292 : 330, dark: true);
        // A common shear keeps the solid numeral on the same axis as the title.
        var origin = new Vector2(98 + layout.Inset, 237 + layout.Top);
        canvas.DrawSetTransformMatrix(new Transform2D(Vector2.Right, new(-.123f, 1), origin));
        if (zh)
        {
            canvas.Text("杀戮尖塔", -6, -3, 504, 125, theme.Bold, PageText);
            canvas.Text("2", 498, 0, 107, 150, theme.Digit, PageText);
            canvas.DrawSetTransform(origin);
            canvas.DrawRect(new(0, 96, 60, 9), PageText);
            canvas.Text("SLAY THE SPIRE 2", 80, 100, 456, 30, theme.Wordmark, PageText);
        }
        else
        {
            canvas.Text("SLAY THE", 0, -25, 566, 92, theme.Wordmark, PageText);
            canvas.Text("SPIRE 2", 0, 76, 584, 116, theme.Wordmark, PageText);
        }
        canvas.DrawSetTransform(Vector2.Zero);
    }

    private void Line(float x, float y, float endX, float endY, Color color, float weight = 1) =>
        canvas.DrawLine(new(x, y), new(endX, endY), color, weight, true);
}
