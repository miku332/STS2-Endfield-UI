using Godot;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Orbs;
using static SpireSelect.UiTheme;

namespace SpireSelect.Combat;

internal static class CharacterHudLayout
{
    // Budget for diagonal neighbours on the tighter multiplayer arc, including the outline.
    public static float OrbScale(int slots, bool local) => local
        ? slots switch { >= 10 => .91f, _ => 1f }
        : slots switch { >= 10 => .60f, 9 => .68f, 8 => .78f, 7 => .86f, 6 => .95f, _ => 1f };

    public static Rect2 OrbAmount(bool evoke, bool both, float scale)
    {
        var center = new Vector2(25, 20 - (both && !evoke ? 29 * scale : 0));
        var size = new Vector2(56, 26) * scale;
        return new(center - size / 2, size);
    }

    public static Rect2 Stars(Vector2 energySize) => new(energySize * .5f + new Vector2(99, -32), new(112, 54));
    public static Rect2 Icon => new(5, 5, 44, 44);
    public static Rect2 Count => new(49, 0, 58, 54);
    public static int StarFontSize(string text) => text.Length > 2 ? 24 : 36;
}

internal sealed partial class CombatView
{
    public void Orb(NOrb orb)
    {
        var column = Need<VBoxContainer>(orb, "%LabelContainer");
        var passive = Need<Label>(column, "PassiveAmount");
        var evoke = Need<Label>(column, "EvokeAmount");
        if (column.GetChildCount() != 2) return;

        // Draw after the sprite. The game owns the column's multiplayer visibility and
        // switches the two labels for previews, dark orbs, empty slots and plasma.
        var slots = orb.GetParent();
        bool local = slots.GetParent() is NOrbManager { IsLocal: true };
        void Refresh() => column.QueueRedraw();
        slots.ChildOrderChanged += Refresh;
        restore.Remember(slots, () => slots.ChildOrderChanged -= Refresh);
        foreach (var label in new[] { passive, evoke })
        {
            HideArt(label);
            label.Draw += Refresh;
            label.VisibilityChanged += Refresh;
            restore.Remember(label, () =>
            {
                label.Draw -= Refresh;
                label.VisibilityChanged -= Refresh;
            });
        }
        Paint(column, () =>
        {
            if (orb.Model == null) return;
            DrawAmount(passive, false);
            DrawAmount(evoke, true);
        });

        void DrawAmount(Label label, bool isEvoke)
        {
            if (!label.Visible) return;
            var scale = CharacterHudLayout.OrbScale(slots.GetChildCount(), local);
            var area = CharacterHudLayout.OrbAmount(isEvoke, passive.Visible && evoke.Visible, scale);
            var center = area.GetCenter() - column.Position;
            StatusPaint.Number(column, label.Text, center.X, center.Y, area.Size.X,
                Mathf.RoundToInt((label.Text.Length > 2 ? 22 : 26) * scale), AmountColor(label), Shared.Number);
            // Very long counts can temporarily compress the drawing transform.
            column.DrawSetTransform(Vector2.Zero);
        }
    }

    public void Stars(NStarCounter stars, Vector2 energySize)
    {
        var icon = Need<TextureRect>(stars, "Icon");
        var label = Need<RichTextLabel>(stars, "%CountLabel");
        if (icon.Texture == null || icon.Size.X <= 0 || icon.Size.Y <= 0) return;

        // Keep the native rotation pivots and shader in the original icon's coordinate space.
        var original = icon.Size;
        restore.Geometry(icon);
        restore.Geometry(stars);
        var plate = CharacterHudLayout.Stars(energySize);
        stars.Scale = Vector2.One;
        stars.Size = plate.Size;
        stars.Position = plate.Position;
        icon.Size = original;
        icon.Position = CharacterHudLayout.Icon.Position;
        icon.Scale = CharacterHudLayout.Icon.Size / original;
        HideArt(label);
        label.Draw += stars.QueueRedraw;
        restore.Remember(label, () => label.Draw -= stars.QueueRedraw);
        Paint(stars, () =>
        {
            // Follow the game's interpolated display, including the initial zero.
            var text = label.GetParsedText().Trim();
            var area = CharacterHudLayout.Count;
            stars.DrawRect(new(Vector2.Zero, plate.Size), new Color(Ink, .91f));
            StatusPaint.Number(stars, text, area.GetCenter().X, area.GetCenter().Y, area.Size.X,
                CharacterHudLayout.StarFontSize(text), text == "0" ? new Color("ff685a") : Colors.White, Shared.Number);
        });
    }
}
