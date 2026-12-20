using Godot;

namespace SpireSelect;

internal sealed class UiTheme
{
    public static readonly Color Ink = new("161616"), Paper = new("f4f4f2"),
        Yellow = new("fffa00"), Bar = new("191919"), KeyFill = new("363636"),
        CommonCardEdge = new("c7c8be"), DeleteRed = new("b3261e");

    // Store both palettes once. The shared fonts and tower mask survive a theme change.
    private sealed record Palette(Color Muted, Color Rule, Color Chip, Color PageBase, Color PageText,
        Color PageMuted, Color PageRule, Color PageTile, Color PageGrid, Color Sheet, Color Recess,
        Color Raised, Color CardPaper, Color PanelYellow, Color LowGold);

    private static readonly Palette Dark = new(
        Muted: new("404443"), Rule: new("909795"), Chip: new("cdd1ce"),
        PageBase: new("303334"), PageText: new("e7e7df"), PageMuted: new("bfc3c0"),
        PageRule: new("606566"), PageTile: new("434849"), PageGrid: new("ffffff08"),
        Sheet: new("c4c8c6"), Recess: new("b6bcba"), Raised: new("d5d8d3"),
        CardPaper: new("e2e4df"), PanelYellow: new("dcd936"), LowGold: new("ff8d7c"));
    private static readonly Palette Light = new(
        Muted: new("555553"), Rule: new("b9b9b5"), Chip: new("dfdfdc"),
        PageBase: Paper, PageText: Ink, PageMuted: new("555553"),
        PageRule: new("b9b9b5"), PageTile: new("dedfdb"), PageGrid: new("52625b0b"),
        Sheet: Paper, Recess: new("e6e6e3"), Raised: Colors.White,
        CardPaper: Paper, PanelYellow: Yellow, LowGold: new("ae2d25"));
    private static Palette Current => ThemePreference.IsLight ? Light : Dark;

    public static Color Muted => Current.Muted;
    public static Color Rule => Current.Rule;
    public static Color Chip => Current.Chip;
    public static Color PageBase => Current.PageBase;
    public static Color PageText => Current.PageText;
    public static Color PageMuted => Current.PageMuted;
    public static Color PageRule => Current.PageRule;
    public static Color PageTile => Current.PageTile;
    public static Color PageGrid => Current.PageGrid;
    public static Color Sheet => Current.Sheet;
    public static Color Recess => Current.Recess;
    public static Color Raised => Current.Raised;
    public static Color CardPaper => Current.CardPaper;
    public static Color PanelYellow => Current.PanelYellow;
    public static Color LowGold => Current.LowGold;

    private static readonly Lazy<UiTheme> instance = new(() => new UiTheme());
    public static UiTheme Shared => instance.Value;
    public readonly Texture2D Tower;
    private readonly Lazy<Texture2D> link = new(() => LoadTexture("network-link.png", true));
    private readonly Lazy<Texture2D> banners = new(() => LoadTexture("combat-banners.png", true));
    public Texture2D Banners => banners.Value;
    public Texture2D NetworkLink => link.Value;
    public readonly Font Body, Bold, Label, Number, Wordmark, Digit;

    private static Texture2D LoadTexture(string name, bool mipmaps = false)
    {
        using var image = new Image();
        if (image.LoadPngFromBuffer(Read(name)) != Error.Ok)
            throw new InvalidDataException(name);
        if (mipmaps) image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    // The source is a black drawing on opaque white. Keep coverage only so both
    // light and dark pages can tint the same texture without a rectangular matte.
    internal static byte[] LineMask(byte[] luminance)
    {
        var mask = new byte[luminance.Length * 2];
        for (int i = 0; i < luminance.Length; i++)
        {
            mask[2 * i] = 255;
            mask[2 * i + 1] = (byte)(255 - luminance[i]);
        }
        return mask;
    }

    private static Texture2D LoadTower()
    {
        using var source = new Image();
        if (source.LoadPngFromBuffer(Read("spire.png")) != Error.Ok)
            throw new InvalidDataException("spire.png");
        source.Convert(Image.Format.L8);
        using var mask = Image.CreateFromData(source.GetWidth(), source.GetHeight(), false,
            Image.Format.La8, LineMask(source.GetData()));
        return ImageTexture.CreateFromImage(mask);
    }

    private UiTheme()
    {
        Tower = LoadTower();
        string[] families = ["Noto Sans SC", "Source Han Sans SC", "Microsoft YaHei UI", "Microsoft YaHei", "Noto Sans CJK SC"];
        Body = new SystemFont { FontNames = families, FontWeight = 500 };
        Bold = new SystemFont { FontNames = families, FontWeight = 900 };
        var saira = new FontFile { Data = Read("Saira.ttf") };
        var ts = TextServerManager.GetPrimaryInterface();
        Font Wide(int width, int spacing, int weight = 700) => new FontVariation
        {
            BaseFont = saira,
            SpacingGlyph = spacing,
            VariationOpentype = new Godot.Collections.Dictionary
            {
                [ts.NameToTag("wdth")] = width,
                [ts.NameToTag("wght")] = weight
            }
        };
        Label = Wide(125, 2);
        Number = Wide(112, 0);
        Wordmark = Wide(125, 6, 800);
        Digit = Wide(100, 0, 710);
    }

    private static byte[] Read(string name)
    {
        using var stream = typeof(Entry).Assembly.GetManifestResourceStream(name)
            ?? throw new FileNotFoundException(name);
        var data = new byte[stream.Length];
        stream.ReadExactly(data);
        return data;
    }
}
