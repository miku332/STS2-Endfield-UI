using Godot;
using HarmonyLib;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace SpireSelect.Combat;

[HarmonyPatch(typeof(NCombatUi), nameof(NCombatUi.Activate))]
internal static class CombatPatch
{
    private static void Postfix(NCombatUi __instance, CombatState __0)
    {
        try
        {
            var language = LocManager.Instance?.Language;
            if (language is not ("zhs" or "eng") || LocalContext.GetMe(__0) is not { } player) return;
            var ui = __instance;
            var counter = ui.EnergyCounterContainer.GetChildren().OfType<NEnergyCounter>().LastOrDefault();
            if (counter != null) Mount(counter, view => view.Energy(counter, player));
            Mount(ui.EndTurnButton, view => view.EndTurn(ui.EndTurnButton, player, language == "zhs"));
            foreach (var pile in new NCombatCardPile[] { ui.DrawPile, ui.DiscardPile, ui.ExhaustPile })
                Mount(pile, view => view.Pile(pile));
            GD.Print("[Endfield-UI] Combat UI initialized");
        }
        catch (Exception e) { GD.PushWarning($"[Endfield-UI] Combat UI: {e.GetType().Name}"); }
    }

    internal static void Mount(Control node, Action<CombatView> attach)
    {
        var view = new CombatView(node);
        view.Guard(() => attach(view));
    }
}

// Each stock control owns its own cleanup. A missing icon must not affect the other controls.
internal sealed partial class CombatView
{
    private readonly Restore restore = new();
    private readonly string name;
    private bool stopped;

    public CombatView(Control node)
    {
        name = node.GetType().Name;
        node.TreeExiting += Stop;
        restore.Remember(node, () => node.TreeExiting -= Stop);
    }

    private void Stop()
    {
        stopped = true;
        restore.Dispose();
    }

    private Action Guarded(Action action) => () => Guard(action);

    public void Guard(Action action)
    {
        if (stopped) return;
        try { action(); }
        catch (Exception e)
        {
            Stop();
            GD.PushWarning($"[Endfield-UI] Restored {name}: {e.GetType().Name}");
        }
    }

    private static T Need<T>(Node node, string path) where T : Node =>
        node.GetNodeOrNull<T>(path) ?? throw new InvalidOperationException(path);

    private void HideArt(CanvasItem item)
    {
        var old = item.SelfModulate;
        restore.Remember(item, () => item.SelfModulate = old);
        item.SelfModulate = Colors.Transparent;
    }

    private void Paint(Control canvas, Action paint)
    {
        var render = Guarded(paint);
        canvas.Draw += render;
        restore.Remember(canvas, () => { canvas.Draw -= render; canvas.QueueRedraw(); });
        canvas.QueueRedraw();
    }

    public void Energy(NEnergyCounter counter, Player player)
    {
        var label = Need<Label>(counter, "Label");
        var layers = Need<Control>(counter, "Layers");
        var pool = player.Character.CardPool;
        string path = EnergyIconHelper.GetPath(pool);
        if (!ResourceLoader.Exists(path) || ResourceLoader.Load<Texture2D>(path) is not { } icon) return;
        var color = pool.EnergyColorName == "ironclad" ? new Color("ff5641") : player.Character.NameColor;
        // The game changes Layers.Modulate on every energy refresh. Hide the group independently.
        bool visible = layers.Visible;
        restore.Remember(layers, () => layers.Visible = visible);
        layers.Visible = false;
        HideArt(label);
        if (counter.GetChildren().OfType<NStarCounter>().FirstOrDefault() is { } stars)
            CombatPatch.Mount(stars, view => view.Stars(stars, counter.Size));
        label.Draw += counter.QueueRedraw;
        restore.Remember(label, () => label.Draw -= counter.QueueRedraw);
        Paint(counter, () => CombatPaint.Energy(counter, EnergyReading.Parse(label.Text), color, icon));
    }

    public void EndTurn(NEndTurnButton button, Player player, bool zh)
    {
        var visuals = Need<Control>(button, "Visuals");
        var label = Need<Label>(visuals, "Label");
        var glow = Need<TextureRect>(visuals, "Glow");
        HideArt(Need<TextureRect>(visuals, "Image"));
        HideArt(Need<TextureRect>(visuals, "GlowVfx"));
        HideArt(glow);
        HideArt(label);
        // Keep the original focus/press movement, hotkey, long-press bar and multiplayer votes.
        var tree = button.GetTree();
        TurnDisplay last = default;
        void Refresh()
        {
            if (!button.IsVisibleInTree() || player.PlayerCombatState is not { } combat) return;
            var next = new TurnDisplay(combat.TurnNumber, label.Text, button.IsEnabled,
                ButtonPatch.Focused(button), glow.Modulate.A > .25f);
            if (next == last) return;
            last = next;
            visuals.QueueRedraw();
        }
        var tick = Guarded(Refresh);
        tree.ProcessFrame += tick;
        restore.Remember(tree, () => tree.ProcessFrame -= tick);
        Refresh();
        Paint(visuals, () => CombatPaint.EndTurn(visuals, last, zh));
    }

    public void Pile(NCombatCardPile pile)
    {
        var icon = Need<TextureRect>(pile, "Icon");
        var container = Need<Control>(pile, "CountContainer");
        var label = Need<MegaLabel>(container, "Count");
        if (icon.Texture == null) return;
        if (container.GetNodeOrNull<TextureRect>("Background") is { } background) HideArt(background);
        // Keep the animated icon and counter as native children. The exhaust pile sits above End Turn.
        bool draw = pile is NDrawPileButton, exhaust = pile is NExhaustPileButton;
        restore.Geometry(icon);
        icon.Size = Vector2.One * 72;
        icon.PivotOffset = icon.Size * .5f;
        icon.Position = new(draw ? 7 : 1, exhaust ? -14 : 4);
        restore.Geometry(label);
        int max = label.MaxFontSize;
        var font = label.GetThemeFont("font");
        var ink = label.GetThemeColor("font_color");
        var edge = label.GetThemeColor("font_outline_color");
        int outline = label.GetThemeConstant("outline_size");
        restore.Remember(label, () =>
        {
            label.MaxFontSize = max;
            label.AddThemeFontOverride("font", font);
            label.AddThemeColorOverride("font_color", ink);
            label.AddThemeColorOverride("font_outline_color", edge);
            label.AddThemeConstantOverride("outline_size", outline);
        });
        label.MaxFontSize = exhaust ? 28 : 36;
        label.AddThemeFontOverride("font", UiTheme.Shared.Number);
        label.AddThemeColorOverride("font_color", Colors.White);
        label.AddThemeColorOverride("font_outline_color", UiTheme.Ink);
        label.AddThemeConstantOverride("outline_size", 4);
        label.Size = exhaust ? new(42, 48) : new(56, 64);
        label.PivotOffset = label.Size * .5f;
        // Both controls share the same parent space and scale around their own centers.
        var center = PileLayout.CountCenter(draw, exhaust, icon.GetRect());
        label.Position = center - container.Position - label.PivotOffset;
    }
}
