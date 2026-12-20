using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Relics;
using MegaCrit.Sts2.Core.Nodes.Screens.PotionLab;
using MegaCrit.Sts2.Core.Nodes.Screens.RelicCollection;
using static SpireSelect.UiTheme;

namespace SpireSelect;

// Style only the text controls the game has already created. Re-enumerating the tip
// source can repeat game logic. The separate card preview container stays untouched.
[HarmonyPatch(typeof(NHoverTipSet), "Init")]
internal static class TipPatch
{
    [HarmonyPostfix]
    private static void After(NHoverTipSet __instance, Control __0)
    {
        if (!UiScope.IsGameType(__instance.GetType())) return;
        var language = LocManager.Instance?.Language;
        if (language is not ("zhs" or "eng")) return;
        // Keep native tip initialization and discovery bookkeeping. The collection
        // shows the primary effect in its side panel and extra tips in the inspector.
        if (__0 is NRelicCollectionEntry && __0.HasMeta("spire_collection_detail"))
        {
            __instance.Visible = false;
            return;
        }
        var undo = new Restore();
        try
        {
            if (__instance.GetNodeOrNull<VFlowContainer>("textHoverTipContainer") is not { } flow) return;
            var tips = flow.GetChildren().OfType<MarginContainer>().ToArray();
            if (tips.Length == 0 || tips.Length != flow.GetChildCount() ||
                tips.Any(t => !HasStandardLayout(t))) return;

            // The lab has no click-through inspector. Keep keyword and card tips available.
            if (__0 is NLabPotionHolder && __0.HasMeta("spire_collection_detail"))
            {
                var primary = tips[0];
                undo.Remember(primary, () => primary.Visible = true);
                primary.Visible = false;
                tips = tips[1..];
                if (tips.Length == 0)
                {
                    flow.Size = Vector2.Zero;
                    return;
                }
            }
            var oldSize = flow.Size;
            var oldAlign = flow.Alignment;
            undo.Remember(flow, () => { flow.Size = oldSize; flow.Alignment = oldAlign; });
            var heights = new float[tips.Length];
            for (int i = 0; i < tips.Length; i++)
                heights[i] = Style(tips[i], i == 0 ? __0 : null, language == "zhs", undo);
            float height = TipStyle.StackHeight(heights, __instance.GetViewportRect().Size.Y, out bool wrap);
            flow.Alignment = wrap ? FlowContainer.AlignmentMode.Center : FlowContainer.AlignmentMode.Begin;
            flow.UpdateMinimumSize();
            flow.Size = new(360, height);
            flow.QueueSort();
        }
        catch (Exception error)
        {
            undo.Dispose();
            GD.PushWarning($"[Endfield-UI] Original hover tips retained: {error.GetType().Name}");
        }
    }

    // Packaged scenes can have remapped paths. Match the supported hierarchy instead.
    private static bool HasStandardLayout(MarginContainer tip)
    {
        const string column = "TextContainer/VBoxContainer/";
        return tip.GetNodeOrNull<NinePatchRect>("Bg") != null &&
            tip.GetNodeOrNull<NinePatchRect>("Shadow") != null &&
            tip.GetNodeOrNull<Label>(column + "HBoxContainer/Title") != null &&
            tip.GetNodeOrNull<TextureRect>(column + "HBoxContainer/Icon") != null &&
            tip.GetNodeOrNull<RichTextLabel>(column + "Description") is { FitContent: true };
    }

    private static float Style(MarginContainer tip, Control? primaryOwner, bool zh, Restore undo)
    {
        var margin = tip.GetNode<MarginContainer>("TextContainer");
        var column = margin.GetNode<VBoxContainer>("VBoxContainer");
        var row = column.GetNode<HBoxContainer>("HBoxContainer");
        var title = row.GetNode<Label>("Title");
        var icon = row.GetNode<TextureRect>("Icon");
        var body = column.GetNode<RichTextLabel>("Description");
        var bg = tip.GetNode<NinePatchRect>("Bg");
        var shadow = tip.GetNode<NinePatchRect>("Shadow");
        var theme = Shared;
        var oldMinimum = body.CustomMinimumSize;
        var oldBody = body.Size;
        var oldSize = tip.Size;
        undo.Remember(tip, () => tip.Size = oldSize);
        undo.Remember(body, () => { body.CustomMinimumSize = oldMinimum; body.Size = oldBody; });

        // Only the first tip can borrow its owner's relic icon.
        Texture2D? relic = primaryOwner switch
        {
            NRelicInventoryHolder inventory => inventory.Relic.Icon.Texture,
            NRelicBasicHolder holder => holder.Relic.Icon.Texture,
            _ => null
        };
        bool power = icon.Texture?.ResourcePath.Contains("/power_atlas.sprites/") == true;
        string kind = relic != null ? zh ? "遗物" : "Relic" : power ? zh ? "状态" : "Power" : "";
        bool debuff = bg.Material != null;
        if (title.Visible && icon.Texture == null && relic != null)
        {
            undo.Remember(icon, () => icon.Texture = null);
            icon.Texture = relic;
        }
        // An empty TextureRect still contributes the row's separation. Collapse it
        // before measuring, leaving any additional game-provided icons in place.
        if (icon.Texture == null) Set(icon, "visible", false);
        if (title.Visible && row.GetChildren().OfType<TextureRect>().Any(item => item.Visible && item.Texture != null))
        {
            int titleIndex = title.GetIndex();
            undo.Remember(row, () => row.MoveChild(title, titleIndex));
            row.MoveChild(title, -1);
            if (icon.Visible) Set(icon, "custom_minimum_size", new Vector2(36, 36));
        }

        void Set(Control node, string key, Variant value)
        {
            var previous = node.Get(key);
            undo.Remember(node, () => node.Set(key, previous));
            node.Set(key, value);
        }
        Set(shadow, "visible", false);
        Set(bg, "visible", false);
        Set(tip, "theme_override_constants/margin_right", 0);
        Set(tip, "theme_override_constants/margin_bottom", 0);
        Set(margin, "theme_override_constants/margin_left", 20);
        Set(margin, "theme_override_constants/margin_right", 20);
        Set(margin, "theme_override_constants/margin_top", 14);
        Set(margin, "theme_override_constants/margin_bottom", 16);
        Set(column, "theme_override_constants/separation", 6);
        Set(row, "theme_override_constants/separation", 9);
        Set(title, "theme_override_fonts/font", theme.Bold);
        Set(title, "theme_override_font_sizes/font_size", 23);
        Set(title, "theme_override_colors/font_color", Paper);
        Set(title, "theme_override_colors/font_shadow_color", Colors.Transparent);
        Set(body, "theme_override_fonts/normal_font", theme.Body);
        Set(body, "theme_override_fonts/bold_font", theme.Bold);
        Set(body, "theme_override_font_sizes/normal_font_size", 20);
        Set(body, "theme_override_font_sizes/bold_font_size", 20);
        Set(body, "theme_override_colors/default_color", Paper);
        Set(body, "theme_override_colors/font_shadow_color", Colors.Transparent);
        Set(body, "theme_override_constants/line_separation", 1);

        // Measure at the final wrap width before the caller positions the whole stack.
        body.CustomMinimumSize = new(320, oldMinimum.Y);
        body.Size = new(320, oldBody.Y);
        foreach (Control part in new Control[] { body, title, icon, row, column, margin, tip })
            part.UpdateMinimumSize();
        tip.ResetSize();
        bool titled = title.Visible;
        void Paint() => TipStyle.Frame(tip, row, debuff, titled, kind);
        tip.Draw += Paint;
        undo.Remember(tip, () => tip.Draw -= Paint);
        tip.QueueRedraw();
        return tip.Size.Y;
    }
}
