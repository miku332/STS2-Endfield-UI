using Godot;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using static SpireSelect.UiTheme;

namespace SpireSelect.TopBar;

internal sealed class BarView(NTopBar bar, Restore restore, bool zh, bool dread)
{
    private bool stopped;

    public void Attach(string name, string english)
    {
        HideArt(Need<TextureRect>(bar, "BgImage"));
        Paint(bar, () => BarPaint.Background(bar));
        Portrait(name, english);
        Resources();
        Route();
        Menu(bar.Map, zh ? "地图" : "MAP", 152);
        Menu(bar.Deck, zh ? "牌组" : "DECK", 196, Need<Label>(bar.Deck, "DeckCardCount"));
        Menu(bar.Pause, zh ? "设置" : "SETTINGS", zh ? 144 : 182);
        Number(Need<Label>(bar.Timer, "TimerLabel"), Paper);
        Layout();
    }

    private static T Need<T>(Node root, string path) where T : Node =>
        root.GetNodeOrNull<T>(path) ?? throw new InvalidOperationException($"{root.Name}/{path}");

    private Action Guarded(Action action) => () =>
    {
        if (stopped) return;
        try { action(); }
        catch (Exception e)
        {
            stopped = true;
            restore.Dispose();
            GD.PushWarning($"[Endfield-UI] Restored top bar: {e.GetType().Name}");
        }
    };

    private void Paint(Control node, Action draw)
    {
        var render = Guarded(draw);
        node.Draw += render;
        restore.Remember(node, () => { node.Draw -= render; node.QueueRedraw(); });
        node.QueueRedraw();
    }

    private void HideArt(CanvasItem item)
    {
        var tint = item.SelfModulate;
        restore.Remember(item, () => item.SelfModulate = tint);
        item.SelfModulate = Colors.Transparent;
    }

    private void Minimum(Control node, float width)
    {
        var old = node.CustomMinimumSize;
        restore.Remember(node, () => node.CustomMinimumSize = old);
        node.CustomMinimumSize = new(width, old.Y);
    }

    private void Number(Label label, Color color)
    {
        Font? font = label.HasThemeFontOverride("font") ? label.GetThemeFont("font") : null;
        Color? ink = label.HasThemeColorOverride("font_color") ? label.GetThemeColor("font_color") : null;
        Color? shadow = label.HasThemeColorOverride("font_shadow_color") ? label.GetThemeColor("font_shadow_color") : null;
        int? outline = label.HasThemeConstantOverride("outline_size") ? label.GetThemeConstant("outline_size") : null;
        restore.Remember(label, () =>
        {
            if (font != null) label.AddThemeFontOverride("font", font); else label.RemoveThemeFontOverride("font");
            if (ink.HasValue) label.AddThemeColorOverride("font_color", ink.Value); else label.RemoveThemeColorOverride("font_color");
            if (shadow.HasValue) label.AddThemeColorOverride("font_shadow_color", shadow.Value); else label.RemoveThemeColorOverride("font_shadow_color");
            if (outline.HasValue) label.AddThemeConstantOverride("outline_size", outline.Value); else label.RemoveThemeConstantOverride("outline_size");
        });
        label.AddThemeFontOverride("font", Shared.Number);
        label.AddThemeColorOverride("font_color", color);
        label.AddThemeColorOverride("font_shadow_color", Colors.Transparent);
        label.AddThemeConstantOverride("outline_size", 0);
    }

    // These children use anchors in the game. Keep the title and badge inside the same hover target.
    private void Place(Control node, Rect2 box)
    {
        restore.Geometry(node);
        var anchors = (node.AnchorLeft, node.AnchorTop, node.AnchorRight, node.AnchorBottom);
        restore.Remember(node, () => (node.AnchorLeft, node.AnchorTop, node.AnchorRight, node.AnchorBottom) = anchors);
        node.SetAnchorsPreset(Control.LayoutPreset.TopLeft);
        node.Size = box.Size;
        node.Position = box.Position;
    }

    private void Portrait(string name, string english)
    {
        var tip = bar.PortraitTip;
        var badge = Need<TextureRect>(tip, "AscensionIcon");
        var rank = Need<Label>(badge, "AscensionLabel");
        HideArt(Need<TextureRect>(tip, "Bg"));
        Minimum(tip, badge.Visible ? 265 : 196);
        Place(bar.Portrait, new(5, 8, 56, 56));
        Place(badge, new(199, 17, 30, 38));
        Place(rank, new(30, 0, 36, 38));
        Number(rank, dread ? rank.GetThemeColor("font_color") : Paper);
        Paint(tip, () => BarPaint.Identity(tip, name, english, zh));
    }

    private void Resources()
    {
        var hp = Need<Label>(bar.Hp, "HpLabel");
        Minimum(Need<TextureRect>(bar.Hp, "HpIcon"), 42);
        Minimum(hp, 116);
        HideArt(hp);
        RepaintOnChange(hp, bar.Hp);
        Paint(bar.Hp, () => BarPaint.Health(bar.Hp, hp.Text, hp.GetRect()));
        Minimum(Need<Control>(bar.Gold, "Spacer"), 0);
        Minimum(Need<TextureRect>(bar.Gold, "GoldIcon"), 40);
        var gold = Need<Label>(bar.Gold, "GoldLabel");
        Minimum(gold, 62);
        Number(gold, new Color("f8ca68"));
        Paint(bar.Gold, () => BarPaint.Divider(bar.Gold));
        var potions = bar.PotionContainer;
        HideArt(Need<NinePatchRect>(potions, "PotionBg"));
        var slots = Need<Container>(potions, "MarginContainer/PotionHolders");
        slots.SortChildren += slots.QueueRedraw;
        restore.Remember(slots, () => slots.SortChildren -= slots.QueueRedraw);
        Paint(slots, () =>
        {
            foreach (var holder in potions.Holders)
                if (holder.Visible) BarPaint.Potion(slots, holder.GetRect());
        });
        Paint(potions, () => BarPaint.Divider(potions));
    }

    private void Route()
    {
        var route = bar.RoomIconsContainer;
        var flags = route.SizeFlagsHorizontal;
        restore.Remember(route, () => route.SizeFlagsHorizontal = flags);
        route.SizeFlagsHorizontal = Control.SizeFlags.Expand | Control.SizeFlags.ShrinkCenter;
        Number(Need<Label>(bar.FloorIcon, "FloorNumLabel"), Paper);
        Paint(route, () => BarPaint.Route(route));
    }

    private void RepaintOnChange(Label label, Control parent)
    {
        // Redraw from the displayed value, including intermediate values during health tweens.
        label.Draw += parent.QueueRedraw;
        restore.Remember(label, () => label.Draw -= parent.QueueRedraw);
    }

    private void Menu(NButton button, string title, float width, Label? count = null)
    {
        var image = Need<TextureRect>(button, "Control/Icon");
        if (image.Texture == null) throw new InvalidOperationException($"{button.Name} icon");
        Minimum(button, width);
        HideArt(image);
        if (button.GetNodeOrNull<Control>("%HotkeyIcon") is { } hint)
        {
            // The controller hint normally sits on the centered icon. Keep it clear of the caption.
            Place(hint, new(0, button == bar.Deck ? 38 : 30, 48, 48));
        }
        if (count != null)
        {
            HideArt(count);
            RepaintOnChange(count, button);
        }
        var state = new ButtonState();
        void Step()
        {
            if (!button.IsVisibleInTree()) return;
            bool hot = ButtonPatch.Focused(button) || (button == bar.Map && NMapScreen.Instance?.IsOpen == true);
            var next = state.Step(button.IsEnabled, hot, ButtonPatch.Pressed(button),
                (float)button.GetProcessDeltaTime(), ButtonPatch.Motion);
            if (state == next) return;
            state = next;
            button.QueueRedraw();
        }
        var update = Guarded(Step);
        var tree = button.GetTree();
        tree.ProcessFrame += update;
        restore.Remember(tree, () => tree.ProcessFrame -= update);
        Paint(button, () => BarPaint.Action(button, image.Texture, title, count?.Text, state));
    }

    private void Layout()
    {
        var left = bar.LeftContainer;
        var right = bar.RightContainer;
        var popup = Need<Label>(bar, "GoldPopup");
        restore.Geometry(left);
        restore.Geometry(right);
        var oldX = popup.Position.X;
        restore.Remember(popup, () => popup.Position = new(oldX, popup.Position.Y));
        void Align()
        {
            if (bar.Size.X <= 0) return;
            var l = left.GetCombinedMinimumSize();
            var r = right.GetCombinedMinimumSize();
            var layout = BarLayout.Fit(bar.Size.X, l.X, r.X);
            var scale = layout.Scale;
            left.Size = new(layout.LeftWidth, Math.Max(80, l.Y));
            right.Size = new(r.X, Math.Max(80, r.Y));
            left.Scale = right.Scale = Vector2.One * scale;
            left.Position = new(BarLayout.Inset, (BarLayout.Height - left.Size.Y * scale) / 2);
            right.Position = new(layout.RightX, (BarLayout.Height - right.Size.Y * scale) / 2);
        }
        var update = Guarded(Align);
        void AlignPopup() => popup.Position = new(left.Position.X + bar.Gold.GetRect().End.X * left.Scale.X - popup.Size.X, popup.Position.Y);
        var repositionPopup = Guarded(AlignPopup);
        bar.Resized += update;
        left.MinimumSizeChanged += update;
        right.MinimumSizeChanged += update;
        left.SortChildren += repositionPopup;
        restore.Remember(bar, () => bar.Resized -= update);
        restore.Remember(left, () => { left.MinimumSizeChanged -= update; left.SortChildren -= repositionPopup; });
        restore.Remember(right, () => right.MinimumSizeChanged -= update);
        Align();
        AlignPopup();
    }
}
