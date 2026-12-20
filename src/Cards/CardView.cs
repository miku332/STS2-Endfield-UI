using Godot;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using static SpireSelect.UiTheme;

namespace SpireSelect.Cards;

internal sealed class CardView(NCard card) : IDisposable
{
    private readonly Restore restore = new();
    private readonly Control body = card.Body;
    private readonly Label title = Need<Label>(card.Body, "TitleLabel");
    private readonly Label type = Need<Label>(card.Body, "TypePlaque/TypeLabel");
    private readonly TextureRect energy = Need<TextureRect>(card.Body, "EnergyIcon");
    private readonly TextureRect star = Need<TextureRect>(card.Body, "StarIcon");
    private readonly MegaLabel cost = Need<MegaLabel>(card.Body, "EnergyIcon/EnergyLabel");
    private MegaLabel? starCost;
    private Vector2? enchantmentVfxOrigin;
    private readonly MegaRichTextLabel description = Need<MegaRichTextLabel>(card.Body, "DescriptionLabel");
    private string? originalText, paperText;
    private bool focused;
    private CardFace face = null!;
    private Label? handIndex;
    private StyleBoxFlat? indexBackground;
    private NHandCardHolder? hand;
    private readonly Restore shortcut = new();

    private static T Need<T>(Node parent, string name) where T : Node =>
        parent.GetNodeOrNull<T>(name) ?? throw new InvalidOperationException(name);

    private static void HideArt(CanvasItem node, Restore undo)
    {
        var color = node.SelfModulate;
        undo.Remember(node, () => node.SelfModulate = color);
        node.SelfModulate = Colors.Transparent;
    }

    public void Attach()
    {
        var portrait = Need<TextureRect>(body, "PortraitCanvasGroup/Portrait");
        if (!portrait.Visible || portrait.Texture == null || !description.BbcodeEnabled)
            throw new InvalidOperationException("Missing card art or rich text");
        var model = card.Model!;
        var accent = model.Pool.EnergyColorName == "ironclad" ? new Color("e94636") : model.Pool.DeckEntryCardColor;
        face = new CardFace(body, portrait.GetParent(), model.Rarity, accent, restore);
        foreach (string name in new[] { "Shadow", "Frame", "PortraitBorder", "TitleBanner", "TypePlaque" })
            HideArt(Need<Control>(body, name), restore);
        HideArt(type, restore);
        HideArt(energy, restore);
        StyleHeader();
        StyleCost(cost);
        restore.Geometry(energy);
        energy.Position = CardGeometry.EnergyCenter - energy.PivotOffset;
        restore.Geometry(portrait);
        var mode = portrait.ExpandMode;
        restore.Remember(portrait, () => portrait.ExpandMode = mode);
        portrait.ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize;
        portrait.Size = new(284, 216);
        portrait.Position = new(-142, -148);
        portrait.PivotOffset = portrait.Size / 2;
        StyleDescription();
        Listen(restore, card, Node.SignalName.TreeEntered, EnterHolder);
        Listen(restore, card, Node.SignalName.TreeExiting, LeaveHolder);
    }

    // A pool adapter may already have cleared callbacks before OnFreedToPool runs.
    private static void Listen(Restore undo, Node source, StringName signal, Action handler)
    {
        var callback = Callable.From(handler);
        var result = source.Connect(signal, callback);
        if (result != Error.Ok) throw new InvalidOperationException($"Cannot connect {signal}: {result}");
        undo.Remember(source, () =>
        {
            if (source.IsConnected(signal, callback)) source.Disconnect(signal, callback);
        });
    }

    private void StyleHeader()
    {
        restore.Geometry(title);
        var settings = title.LabelSettings;
        var alignment = title.HorizontalAlignment;
        bool clip = title.ClipText;
        restore.Remember(title, () =>
        {
            title.LabelSettings = settings;
            title.HorizontalAlignment = alignment;
            title.ClipText = clip;
        });
        title.LabelSettings = new LabelSettings { Font = Shared.Bold };
        title.HorizontalAlignment = HorizontalAlignment.Left;
        title.ClipText = true;
        title.PivotOffset = Vector2.Zero;
    }

    private void StyleCost(MegaLabel cost)
    {
        // Keep the real cost text and its theme colors, including X, randomization and discounts.
        // Both labels are anchored to their icon's center. The parent may be outside
        // the scene tree on pool return, so only round-trip anchor offsets.
        var offsets = (cost.OffsetLeft, cost.OffsetTop, cost.OffsetRight, cost.OffsetBottom);
        var font = cost.GetThemeFont("font");
        int outline = cost.GetThemeConstant("outline_size");
        int shadow = cost.GetThemeConstant("shadow_outline_size");
        int max = cost.MaxFontSize;
        restore.Remember(cost, () =>
        {
            cost.MaxFontSize = max;
            cost.AddThemeFontOverride("font", font);
            cost.AddThemeConstantOverride("outline_size", outline);
            cost.AddThemeConstantOverride("shadow_outline_size", shadow);
            (cost.OffsetLeft, cost.OffsetTop, cost.OffsetRight, cost.OffsetBottom) = offsets;
        });
        cost.MaxFontSize = 42;
        cost.AddThemeFontOverride("font", Shared.Number);
        cost.AddThemeConstantOverride("outline_size", 4);
        cost.AddThemeConstantOverride("shadow_outline_size", 0);
        var box = CardGeometry.CostOffsets;
        (cost.OffsetLeft, cost.OffsetTop, cost.OffsetRight, cost.OffsetBottom) =
            (box.Position.X, box.Position.Y, box.End.X, box.End.Y);
    }

    private void StyleDescription()
    {
        restore.Geometry(description);
        var normal = description.GetThemeFont("normal_font");
        bool bold = description.HasThemeFontOverride("bold_font");
        var oldBold = description.GetThemeFont("bold_font");
        var text = description.GetThemeColor("default_color");
        var shadow = description.GetThemeColor("font_shadow_color");
        int max = description.MaxFontSize;
        restore.Remember(description, () =>
        {
            description.AddThemeFontOverride("normal_font", normal);
            if (bold) description.AddThemeFontOverride("bold_font", oldBold);
            else description.RemoveThemeFontOverride("bold_font");
            description.AddThemeColorOverride("default_color", text);
            description.AddThemeColorOverride("font_shadow_color", shadow);
            description.MaxFontSize = max;
            if (originalText != null && description.Text == paperText) description.SetTextAutoSize(originalText);
        });
        description.AddThemeFontOverride("normal_font", Shared.Body);
        description.AddThemeFontOverride("bold_font", Shared.Bold);
        description.AddThemeColorOverride("default_color", Ink);
        description.AddThemeColorOverride("font_shadow_color", Colors.Transparent);
        description.MaxFontSize = 23;
        description.Size = new(256, 116);
        description.Position = new(-128, 73);
    }

    public void Refresh()
    {
        string raw = description.Text;
        if (raw != paperText)
        {
            if (raw != originalText)
            {
                originalText = raw;
                paperText = CardText.OnPaper(raw);
            }
            description.SetTextAutoSize(paperText!);
        }
        BindHand();
        UpdateFace();
        AlignEnchantment();
    }

    private void AlignEnchantment()
    {
        // UpdateVisuals resets the tab to its native position, but not the VFX overlay.
        var tab = card.EnchantmentTab;
        if (!tab.Visible && enchantmentVfxOrigin == null) return;
        float shift = CardGeometry.EnchantmentShift(energy.Visible, star.Visible, tab.Position.Y);
        if (shift == 0 && enchantmentVfxOrigin == null) return;
        var effect = card.EnchantmentVfxOverride;
        if (enchantmentVfxOrigin == null)
        {
            restore.Geometry(tab);
            restore.Geometry(effect);
            enchantmentVfxOrigin = effect.Position;
        }
        tab.Position += Vector2.Down * shift;
        effect.Position = enchantmentVfxOrigin.Value + Vector2.Down * shift;
    }

    public void SetFocus(bool value)
    {
        focused = value;
        UpdateFace();
    }

    public void UpdateFace()
    {
        if (star.Visible)
        {
            if (starCost == null)
            {
                starCost = Need<MegaLabel>(star, "StarLabel");
                HideArt(star, restore);
                restore.Geometry(star);
                StyleCost(starCost);
                face.AttachStar(star, restore);
            }
            star.Position = CardGeometry.StarCenter(energy.Visible) - star.PivotOffset;
        }
        face.Update(title, type.Text, cost, star.Visible ? starCost : null, energy.Visible, hand != null, focused);
        if (handIndex != null && indexBackground != null)
        {
            handIndex.LabelSettings.FontColor = focused ? Ink : Paper;
            indexBackground.BgColor = focused ? Yellow : Ink;
        }
    }

    private void EnterHolder()
    {
        try { BindHand(); UpdateFace(); }
        catch (Exception error) { CardPatch.Failed(card, error); }
    }

    private void BindHand()
    {
        var holder = card.GetParent() as NHandCardHolder;
        if (holder == hand) return;
        LeaveHolder();
        hand = holder;
        if (holder?.GetNodeOrNull<Label>("HandIndex") is not { } index) return;
        shortcut.Geometry(index);
        var settings = index.LabelSettings;
        var alignment = index.VerticalAlignment;
        var background = index.HasThemeStyleboxOverride("normal") ? index.GetThemeStylebox("normal") : null;
        shortcut.Remember(index, () =>
        {
            index.LabelSettings = settings;
            index.VerticalAlignment = alignment;
            if (background == null) index.RemoveThemeStyleboxOverride("normal");
            else index.AddThemeStyleboxOverride("normal", background);
        });
        handIndex = index;
        indexBackground = new StyleBoxFlat { BgColor = Ink };
        index.AddThemeStyleboxOverride("normal", indexBackground);
        index.LabelSettings = new LabelSettings { Font = Shared.Number, FontSize = 27, FontColor = Paper };
        index.VerticalAlignment = VerticalAlignment.Center;
        index.Size = CardGeometry.Index.Size;
        index.Position = CardGeometry.Index.GetCenter() - index.Size / 2;
    }

    private void LeaveHolder()
    {
        shortcut.Dispose();
        hand = null;
        handIndex = null;
        indexBackground = null;
        focused = false;
    }

    public void Dispose()
    {
        LeaveHolder();
        restore.Dispose();
    }
}
