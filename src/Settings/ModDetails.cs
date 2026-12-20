using Godot;
using MegaCrit.Sts2.Core.Modding;
using static SpireSelect.UiTheme;

namespace SpireSelect.Settings;

// A single independently scrollable column keeps errors, images and long descriptions readable.
internal sealed class ModDetails
{
    private readonly bool zh;
    private readonly VBoxContainer column = new() { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
    private readonly TextureRect picture = new()
    {
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        MouseFilter = Control.MouseFilterEnum.Ignore
    };
    private readonly Label title, author, version, description, error;
    private readonly PanelContainer alert = new();
    public ScrollContainer View { get; } = new()
    {
        HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
        Visible = false
    };
    public float Height => View.Visible ? column.GetCombinedMinimumSize().Y : 0;

    public ModDetails(Control parent, bool zh)
    {
        this.zh = zh;
        parent.AddChild(View);
        View.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
        var bar = View.GetVScrollBar();
        bar.AddThemeStyleboxOverride("scroll", new StyleBoxFlat { BgColor = Chip, ContentMarginLeft = 9 });
        foreach (string part in new[] { "grabber", "grabber_highlight", "grabber_pressed" })
            bar.AddThemeStyleboxOverride(part, new StyleBoxFlat { BgColor = Ink, ContentMarginTop = 22 });
        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_right", 38);
        margin.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        View.AddChild(margin);
        margin.AddChild(column);
        column.AddThemeConstantOverride("separation", 26);
        var top = new Control { CustomMinimumSize = new(0, 24) };
        column.AddChild(top);
        top.Draw += () =>
        {
            top.Text("// MOD DETAILS", 0, 12, 234, 16, Shared.Label);
            top.DrawLine(new(235, 12), new(top.Size.X - 82, 12), Rule);
            for (int i = 0; i < 13; i++)
            {
                float x = top.Size.X - 80 + i * 6;
                top.DrawLine(new(x, 18), new(x + 7, 6), Ink, 2, true);
            }
        };
        title = Text(column, Shared.Bold, 70, Ink);
        var meta = new HBoxContainer();
        meta.AddThemeConstantOverride("separation", 22);
        column.AddChild(meta);
        author = Field(meta, zh ? "作者" : "Author");
        version = Field(meta, zh ? "版本" : "Version");
        column.AddChild(new ColorRect { Color = Ink, CustomMinimumSize = new(0, 3) });
        alert.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = Bar, ContentMarginLeft = 24,
            ContentMarginRight = 24, ContentMarginTop = 18, ContentMarginBottom = 18 });
        column.AddChild(alert);
        var message = new HBoxContainer();
        message.AddThemeConstantOverride("separation", 20);
        alert.AddChild(message);
        var badge = new PanelContainer { SizeFlagsVertical = Control.SizeFlags.ShrinkBegin };
        badge.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = Yellow,
            ContentMarginLeft = 10, ContentMarginRight = 10, ContentMarginTop = 4, ContentMarginBottom = 4 });
        message.AddChild(badge);
        Text(badge, Shared.Bold, 21, Ink, false).Text = zh ? "加载异常" : "Load error";
        error = Text(message, Shared.Body, 22, Paper);
        column.AddChild(picture);
        var heading = new HBoxContainer();
        heading.AddThemeConstantOverride("separation", 16);
        heading.AddChild(new ColorRect { Color = Ink, CustomMinimumSize = new(7, 24),
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter });
        Text(heading, Shared.Bold, 27, Ink).Text = zh ? "模组介绍" : "Description";
        column.AddChild(heading);
        description = Text(column, Shared.Body, 25, new Color("373734"));
        description.AddThemeConstantOverride("line_spacing", 10);
    }

    private static Label Field(HBoxContainer box, string caption)
    {
        Text(box, Shared.Body, 21, Muted, false).Text = caption;
        return Text(box, Shared.Bold, 27, Ink);
    }

    private static Label Text(Control parent, Font font, int size, Color color, bool wrap = true)
    {
        var label = new Label { VerticalAlignment = VerticalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
        if (wrap)
        {
            label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        }
        label.AddThemeFontOverride("font", font);
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        label.AddThemeConstantOverride("outline_size", 0);
        parent.AddChild(label);
        return label;
    }

    public void Clear() => View.Hide();

    public void Fill(Mod mod, Texture2D? image)
    {
        var m = mod.manifest;
        string missing = zh ? "未提供" : "Unknown";
        title.Text = m?.name ?? m?.id ?? missing;
        title.AddThemeFontSizeOverride("font_size", title.Text.Length > 12 ? 54 : 70);
        author.Text = string.IsNullOrWhiteSpace(m?.author) ? missing : m.author;
        version.Text = string.IsNullOrWhiteSpace(m?.version) ? missing : m.version;
        description.Text = string.IsNullOrWhiteSpace(m?.description) ? zh ? "暂无介绍" : "No description" : m.description;
        picture.Visible = image != null;
        picture.Texture = image;
        if (image != null) picture.CustomMinimumSize = new(0, Math.Min(340, image.GetHeight()));
        alert.Visible = mod.errors is { Count: > 0 };
        error.Text = alert.Visible ? string.Join("\n", mod.errors!.Select(e => PlainError(e.GetFormattedText()))) : "";
        View.Show();
        View.ScrollVertical = 0;
    }

    internal static string PlainError(string text) => text.Replace("[red]", "").Replace("[/red]", "")
        .Replace("[blue]", "").Replace("[/blue]", "");
}
