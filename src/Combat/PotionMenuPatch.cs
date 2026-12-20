using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Potions;

namespace SpireSelect.Combat;

[HarmonyPatch(typeof(NPotionPopup), nameof(NPotionPopup._Ready))]
internal static class PotionMenuPatch
{
    // The game centers the popup and positions its tips once, inside _Ready.
    [HarmonyPrefix]
    private static void Before(NPotionPopup __instance)
    {
        var language = LocManager.Instance?.Language;
        if (language is "zhs" or "eng")
            CombatPatch.Mount(__instance, view => view.PotionMenu(__instance, language == "zhs"));
    }
}

internal sealed partial class CombatView
{
    public void PotionMenu(NPotionPopup popup, bool zh)
    {
        var container = Need<TextureRect>(popup, "%Container");
        var bounds = Need<Control>(popup, "%HoverTipBounds");
        var use = Need<NPotionPopupButton>(container, "UseButton");
        var discard = Need<NPotionPopupButton>(container, "DiscardButton");
        var useLabel = Need<Label>(use, "Label");
        var discardLabel = Need<Label>(discard, "Label");
        var useArt = Need<TextureRect>(use, "Background");
        var discardArt = Need<TextureRect>(discard, "Background");
        if (container.GetChildren().OfType<NPotionPopupButton>().Count() != 2) return;

        // Restore the parent first so the anchored buttons return to their original offsets.
        restore.Geometry(use);
        restore.Geometry(discard);
        restore.Geometry(bounds);
        restore.Geometry(popup);
        popup.Size = PotionMenuLayout.Size;
        bounds.Position = PotionMenuLayout.Tips.Position;
        bounds.Size = PotionMenuLayout.Tips.Size;
        HideArt(container);
        Paint(popup, () => CombatPaint.PotionMarker(popup));
        Attach(use, useLabel, useArt, PotionMenuLayout.Use);
        Attach(discard, discardLabel, discardArt, PotionMenuLayout.Discard);

        void Attach(NPotionPopupButton button, Label label, TextureRect background, Rect2 rect)
        {
            // The stock overlay extends past the hit area and would intercept the other row.
            bool visible = background.Visible;
            restore.Remember(background, () => background.Visible = visible);
            background.Visible = false;
            HideArt(label);
            button.Size = rect.Size;
            button.Position = rect.Position;
            var tree = button.GetTree();
            PotionButtonDisplay Read()
            {
                bool directional = NControllerManager.Instance?.IsUsingDirectionalNavigation == true;
                var hovered = button.GetViewport().GuiGetHoveredControl();
                bool over = hovered == button || (hovered != null && button.IsAncestorOf(hovered));
                return PotionButtonDisplay.Read(label.Text, button.IsEnabled, directional, button.HasFocus(), over);
            }
            var last = Read();
            void Refresh()
            {
                if (popup.IsMarkedForRemoval) return;
                var next = Read();
                if (next == last) return;
                last = next;
                button.QueueRedraw();
            }
            var tick = Guarded(Refresh);
            tree.ProcessFrame += tick;
            restore.Remember(tree, () => tree.ProcessFrame -= tick);
            // The original _Ready assigns localized labels and initial availability after this prefix.
            Paint(button, () => CombatPaint.PotionButton(button, Read(), zh));
        }
    }
}
