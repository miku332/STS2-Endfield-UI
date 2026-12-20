using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Orbs;
using static SpireSelect.UiTheme;

namespace SpireSelect.Combat;

[HarmonyPatch]
internal static class StatusPatch
{
    private static bool Supported => LocManager.Instance?.Language is "zhs" or "eng";

    [HarmonyPostfix, HarmonyPatch(typeof(NOrb), nameof(NOrb._Ready))]
    private static void Orb(NOrb __instance)
    {
        if (Supported) CombatPatch.Mount(__instance, view => view.Orb(__instance));
    }

    // The multiplayer sidebar also uses NHealthBar. Only mount on in-world creature displays.
    [HarmonyPostfix, HarmonyPatch(typeof(NCreatureStateDisplay), nameof(NCreatureStateDisplay.SetCreature))]
    private static void Health(NCreatureStateDisplay __instance)
    {
        if (Supported && __instance.GetParent() is NCreature node)
            CombatPatch.Mount(__instance, view => view.Health(__instance, node.Entity));
    }

    [HarmonyPostfix, HarmonyPatch(typeof(NPower), nameof(NPower._Ready))]
    private static void Power(NPower __instance)
    {
        if (Supported && __instance.GetParent()?.GetParent() is NCreatureStateDisplay)
            CombatPatch.Mount(__instance, view => view.Power(__instance));
    }

    [HarmonyPostfix, HarmonyPatch(typeof(NIntent), nameof(NIntent._Ready))]
    private static void Intent(NIntent __instance)
    {
        if (Supported && __instance.GetParent()?.GetParent() is NCreature)
            CombatPatch.Mount(__instance, view => view.Intent(__instance));
    }
}

internal sealed partial class CombatView
{
    // A child inherits the label's visibility and hover fade, but not its SelfModulate.
    private void ReplaceText(Control label, Action<Control> draw)
    {
        var layer = new Control { Name = "SpireReading", MouseFilter = Control.MouseFilterEnum.Ignore };
        label.AddChild(layer);
        if (layer.GetParent() != label) throw new InvalidOperationException("Cannot attach status text");
        restore.Remember(layer, () => { layer.Hide(); layer.QueueFree(); });
        HideArt(label);
        label.Draw += layer.QueueRedraw;
        restore.Remember(label, () => label.Draw -= layer.QueueRedraw);
        Paint(layer, () => draw(layer));
    }

    private static Color AmountColor(Label label)
    {
        var color = label.GetThemeColor("font_color");
        return color.IsEqualApprox(StsColors.cream) ? Colors.White : color;
    }

    public void Health(NCreatureStateDisplay display, Creature creature)
    {
        var health = Need<NHealthBar>(display, "HealthBar");
        var powers = Need<NPowerContainer>(display, "PowerContainer");
        HealthTrack(health, creature);
        AlignShield(Need<Control>(health, "BlockContainer"), health.HpBarContainer);
        ArrangePowers(powers, health.HpBarContainer);
    }

    private void HealthTrack(NHealthBar health, Creature creature, float? sidebarWidth = null)
    {
        var bar = health.HpBarContainer;
        var container = Need<Control>(bar, "HpForegroundContainer");
        var mask = Need<Control>(container, "Mask");
        var life = Need<Control>(mask, "HpForeground");
        var damage = Need<Control>(mask, "HpMiddleground");
        var poison = Need<Control>(mask, "PoisonForeground");
        var doom = Need<NinePatchRect>(mask, "DoomForeground");
        var outline = Need<Control>(bar, "BlockOutline");
        var block = Need<Control>(health, "BlockContainer");
        var shield = Need<Label>(block, "BlockLabel");
        var hp = Need<Label>(bar, "HpLabel");
        HideArt(Need<Control>(bar, "HpBackground"));
        HideArt(outline);
        restore.Fade(container);

        // Read the same edges the game animates, including delayed damage and lethal previews.
        // The right cap of a non-lethal Doom overlay extends under its native texture margin.
        void DrawBar()
        {
            float width = container.Size.X;
            float Edge(Control part) => part.Visible ? width + part.OffsetRight : 0;
            var bands = HealthBands.Read(width, Edge(damage), Edge(poison), Edge(life),
                Edge(doom) - (life.Visible ? doom.PatchMarginRight : 0));

            StatusPaint.Track(bar, bands, outline.Visible, creature.HpDisplay.IsInfinite(), sidebarWidth);
            // The stock sidebar fades the number on mouse exit. Read its text even during that fade.
            if (sidebarWidth is float w && hp.Visible)
                StatusPaint.Reading(bar, Vector2.Zero, new(w, bar.Size.Y), hp.Text, AmountColor(hp));
        }
        Paint(bar, DrawBar);
        foreach (var part in new Control[] { container, damage, life, poison, doom, outline })
        {
            part.ItemRectChanged += bar.QueueRedraw;
            part.VisibilityChanged += bar.QueueRedraw;
            restore.Remember(part, () =>
            {
                part.ItemRectChanged -= bar.QueueRedraw;
                part.VisibilityChanged -= bar.QueueRedraw;
            });
        }
        hp.Draw += bar.QueueRedraw;
        restore.Remember(hp, () => hp.Draw -= bar.QueueRedraw);
        if (sidebarWidth.HasValue) HideArt(hp);
        else ReplaceText(hp, layer => StatusPaint.Reading(layer, -hp.Position, bar.Size, hp.Text, AmountColor(hp)));
        ReplaceText(shield, layer => StatusPaint.Number(layer, shield.Text, shield.Size.X / 2,
            block.Size.Y / 2 - shield.Position.Y, 42, 23, Colors.White, Shared.Number));
    }

    // Keep the track width stable when armor changes. The game animates the shield vertically
    // and spawns its break effect at the center of this same container.
    private void AlignShield(Control block, Control bar)
    {
        float originalX = block.Position.X;
        void Align()
        {
            float x = bar.Position.X - block.Size.X;
            if (!Mathf.IsEqualApprox(block.Position.X, x)) block.Position = new(x, block.Position.Y);
        }
        var update = Guarded(Align);
        bar.ItemRectChanged += update;
        block.ItemRectChanged += update;
        restore.Remember(bar, () => bar.ItemRectChanged -= update);
        restore.Remember(block, () =>
        {
            block.ItemRectChanged -= update;
            block.Position = new(originalX, block.Position.Y);
        });
        Align();
    }

    private void ArrangePowers(NPowerContainer powers, Control bar)
    {
        float original = powers.Position.Y;
        void Layout()
        {
            float top = bar.Position.Y + new HealthLayout(bar.Size.X, bar.Size.Y).PowerTop;
            if (powers.Position.Y != top) powers.Position = new(powers.Position.X, top);
        }
        // The native container recomputes X and wraps after every power change.
        var update = Guarded(Layout);
        powers.ItemRectChanged += update;
        bar.ItemRectChanged += update;
        restore.Remember(bar, () => bar.ItemRectChanged -= update);
        restore.Remember(powers, () =>
        {
            powers.ItemRectChanged -= update;
            powers.Position = new(powers.Position.X, original);
        });
        Layout();
    }

    public void Power(NPower power)
    {
        var icon = Need<TextureRect>(power, "Icon");
        var count = Need<Label>(power, "AmountLabel");
        restore.Geometry(icon);
        icon.Size = new(32, 32);
        icon.PivotOffset = icon.Size / 2;
        ReplaceText(count, layer =>
        {
            string text = count.Text;
            if (text.Length == 0) return;
            bool wide = text.Length > 1;
            var center = (wide ? new Vector2(30, 29) : new Vector2(39, 16)) - count.Position;
            StatusPaint.Number(layer, text, center.X, center.Y, wide ? 36 : 17,
                wide ? 18 : 21, AmountColor(count), Shared.Number);
        });
    }

    public void Intent(NIntent intent)
    {
        var holder = Need<Control>(intent, "IntentHolder");
        var sprite = Need<Sprite2D>(holder, "Intent");
        var particles = Need<CpuParticles2D>(holder, "IntentParticle");
        var value = Need<RichTextLabel>(holder, "Value");
        var original = intent.CustomMinimumSize;
        var spritePosition = sprite.Position;
        var particlePosition = particles.Position;
        restore.Remember(intent, () => intent.CustomMinimumSize = original);
        restore.Remember(sprite, () => sprite.Position = spritePosition);
        restore.Remember(particles, () => particles.Position = particlePosition);
        // Keep the animated sprite, particles and formatted single/multi-hit values together.
        // HBoxContainer centers the group and supplies a hover target for the entire reading.
        string? previous = null;
        void Layout()
        {
            var text = value.GetParsedText();
            if (text == previous) return;
            previous = text;
            float width = HealthBands.IntentWidth(Shared.Number.GetStringSize(text, fontSize: 31).X);
            intent.CustomMinimumSize = new(width, original.Y);
            sprite.Position = text.Length == 0 ? spritePosition : new(29, 31);
            particles.Position = text.Length == 0 ? particlePosition : sprite.Position;
        }
        var update = Guarded(Layout);
        value.Draw += update;
        restore.Remember(value, () => value.Draw -= update);
        ReplaceText(value, layer =>
        {
            if (string.IsNullOrEmpty(previous)) return;
            float space = intent.CustomMinimumSize.X - 61;
            var center = new Vector2(54 + space / 2, 31) - value.Position;
            StatusPaint.Number(layer, previous, center.X, center.Y, space, 31, Colors.White, Shared.Number);
        });
    }
}
