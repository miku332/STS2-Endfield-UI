using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.UI;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using SpireSelect.Cards;
using static SpireSelect.UiTheme;

namespace SpireSelect.Modes;

internal abstract partial class CollectionView<T>
{
    private RichTextLabel body = null!;
    private Texture2D? artwork, characterIcon;
    private string title = "", caption = "", owner = "";
    private LocTable? english;
    private Color tint;

    private void MountDetail()
    {
        if (zh) english = AccessTools.Field(typeof(LocTable), "_fallback")?.GetValue(LocManager.Instance.GetTable(labels.Table)) as LocTable;
        body = new RichTextLabel
        {
            Name = "CollectionEffect", Visible = false, BbcodeEnabled = true, ScrollActive = false,
            MouseFilter = Control.MouseFilterEnum.Ignore, AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        canvas.AddChild(body);
        body.AddThemeFontOverride("normal_font", theme.Body);
        body.AddThemeFontOverride("bold_font", theme.Bold);
        body.AddThemeColorOverride("default_color", Ink);
        body.AddThemeConstantOverride("line_separation", 4);
    }

    protected void ShowPlaceholder(ModelVisibility visibility, Texture2D? icon)
    {
        bool locked = visibility == ModelVisibility.Locked;
        string key = labels.Placeholder + (locked ? ".locked" : ".unknown");
        title = new LocString("main_menu_ui", key + ".title").GetFormattedText();
        caption = locked ? "LOCKED" : "UNKNOWN";
        body.Text = new LocString("main_menu_ui", key + ".description").GetFormattedText();
        artwork = icon;
        tint = locked ? Muted : Ink;
        owner = "";
        characterIcon = null;
    }

    protected void ShowEffect(LocString name, LocString description, Texture2D icon, CharacterModel? character)
    {
        title = name.GetFormattedText();
        caption = english?.HasEntry(name.LocEntryKey) == true ? english.GetRawText(name.LocEntryKey).ToUpperInvariant() : "";
        artwork = icon;
        tint = Colors.White;
        body.Text = CardText.OnPaper(description.GetFormattedText());
        owner = character?.Title.GetFormattedText() ?? "";
        characterIcon = character?.IconTexture;
    }

    private void FitDescription()
    {
        var box = Page.Description;
        body.Position = box.Position;
        body.Size = box.Size;
        for (int size = 24; size >= 16; size--)
        {
            body.AddThemeFontSizeOverride("normal_font_size", size);
            body.AddThemeFontSizeOverride("bold_font_size", size + 1);
            if (body.GetContentHeight() <= box.Size.Y) break;
        }
        bool overflow = body.GetContentHeight() > box.Size.Y;
        body.ScrollActive = overflow;
        body.MouseFilter = overflow ? Control.MouseFilterEnum.Stop : Control.MouseFilterEnum.Ignore;
        body.ScrollToLine(0);
    }

    private void PaintDetail()
    {
        var panel = Page.Detail;
        float x = panel.Position.X + 53, y = layout.Page.Top;
        float right = panel.End.X - 54;
        canvas.Text(zh ? labels.Kind + "详情" : labels.EnglishKind + " DETAILS", x, 184, 220, 21, zh ? theme.Bold : theme.Label);
        if (zh) canvas.Text(labels.EnglishKind + " DETAILS", x + 101, 186, 150, 12, theme.Label, Muted);
        canvas.DrawLine(new(x + 250, 184), new(right, 184), Rule);
        var center = new Vector2(panel.GetCenter().X, y + 412);
        foreach (var axis in new[] { Vector2.Right, Vector2.Down })
            canvas.DrawDashedLine(center - axis * 169, center + axis * 169, Rule, 1, 5);
        for (int i = 0; i < 120; i++)
        {
            var ray = Vector2.Right.Rotated(i * Mathf.Tau / 120);
            canvas.DrawLine(center + ray * 148, center + ray * 155, Rule, 1, true);
        }
        foreach (int dx in new[] { -1, 1 }) foreach (int dy in new[] { -1, 1 })
        {
            var p = center + new Vector2(dx, dy) * 169;
            canvas.DrawPolyline([p - new Vector2(dx * 18, 0), p, p - new Vector2(0, dy * 18)], Muted, 2);
        }
        if (artwork != null)
        {
            var size = artwork.GetSize();
            size *= 232 / Math.Max(size.X, size.Y);
            canvas.DrawTextureRect(artwork, new(center - size / 2, size), false, tint);
        }
        if (zh) canvas.Text(caption, x, y + 651, 456, 16, theme.Label, Muted);
        canvas.Text(title, x, y + (zh ? 702 : 685), 456, 52, theme.Bold);
        if (selected != null)
        {
            var section = sections[selected.Category];
            string label = zh ? section.Title + labels.Kind : section.Caption;
            float w = Math.Min(200, theme.Bold.GetStringSize(label, fontSize: 17).X + 30);
            canvas.DrawRect(new(x, y + 754, w, 34), Bar);
            canvas.Text(label, x + 8, y + 771, w - 16, 17, theme.Bold, Paper, HorizontalAlignment.Center);
            if (characterIcon != null)
            {
                canvas.DrawTextureRect(characterIcon, new(x + w + 18, y + 753, 36, 36), false);
                canvas.Text(owner, x + w + 62, y + 771, 394 - w, 19, theme.Bold);
            }
        }
        canvas.DrawLine(new(x, y + 817), new(right, y + 817), Rule);
    }
}
