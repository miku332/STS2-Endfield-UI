using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Relics;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using static SpireSelect.Shops.ShopLayout;

namespace SpireSelect.Shops;

// Keep the original slot and its click, inspect, tooltip, purchase and restock handlers.
internal sealed class ShopItem(NMerchantSlot slot, int index, bool eventShop)
{
    // NMerchantCard declares a second, unused _hoverTween. The focus handlers use the base field.
    private static readonly System.Reflection.FieldInfo? HoverTween = AccessTools.DeclaredField(typeof(NMerchantSlot), "_hoverTween");
    public NMerchantSlot Slot => slot;
    public int Index => index;
    public bool Hot { get; private set; }
    public bool Stocked => slot.Entry.IsStocked && slot.Visible;
    public bool Sale => slot.Entry is MerchantCardEntry { IsOnSale: true };
    public string Name { get; private set; } = "";
    public Texture2D? Icon { get; private set; }
    public string Price => label.Text;
    public bool Poor => label.Modulate.IsEqualApprox(StsColors.red);
    private readonly Label label = slot.GetNode<Label>("Cost/CostLabel");
    private readonly Control cost = slot.GetNode<Control>("Cost");
    private object? model;

    public void Attach(Restore undo, Action refresh)
    {
        if (HoverTween?.FieldType != typeof(Tween)) throw new InvalidOperationException("Unknown merchant hover animation");
        undo.Geometry(slot);
        undo.Geometry(slot.Hitbox);
        slot.Position = eventShop ? FakeShopLayout.Anchor(index) : Anchor(index);
        slot.PivotOffset = Vector2.Zero;
        slot.Hitbox.PivotOffset = Vector2.Zero;
        bool visible = cost.Visible;
        undo.Remember(cost, () => cost.Visible = visible && slot.Entry.IsStocked);
        switch (slot)
        {
            case NMerchantCard:
                undo.Fade(slot.GetNode<Sprite2D>("SaleVisual"));
                var card = slot.GetNode<Control>("CardHolder");
                undo.Geometry(card);
                card.Scale = Vector2.One * (.75f / SlotScale);
                break;
            case NMerchantRelic or NMerchantPotion:
                bool relic = slot is NMerchantRelic;
                var holder = slot.GetNode<Control>(relic ? "RelicHolder" : "PotionHolder");
                undo.Geometry(holder);
                holder.PivotOffset = Vector2.Zero;
                if (eventShop) break; // Large relics have a native cost-dependent offset. Measure after filling.
                holder.Scale = Vector2.One * (112 / (60 * SlotScale));
                holder.Position = new Vector2(0, -40 / SlotScale) - holder.Scale * (relic ? 34 : 30);
                break;
            case NMerchantCardRemoval:
                var coin = slot.GetNode<Sprite2D>("Visual");
                var original = coin.Transform;
                undo.Remember(coin, () => coin.Transform = original);
                coin.Position = RemovalOffset;
                coin.Scale = Vector2.One * RemovalScale(coin.Texture?.GetHeight() ?? 0);
                if (coin.GetNodeOrNull<Sprite2D>("Visual2") is { } shadow) undo.Fade(shadow);
                break;
        }
        var left = slot.FocusNeighborLeft;
        var right = slot.FocusNeighborRight;
        var top = slot.FocusNeighborTop;
        var bottom = slot.FocusNeighborBottom;
        undo.Remember(slot, () =>
        {
            slot.FocusNeighborLeft = left;
            slot.FocusNeighborRight = right;
            slot.FocusNeighborTop = top;
            slot.FocusNeighborBottom = bottom;
        });
        // Both signals fire after the game queues the scale tween and updates its tooltip.
        // Stop only that tween before its first tick. Purchase feedback uses a separate tween.
        void SetFocus(bool hot)
        {
            if (HoverTween?.GetValue(slot) is Tween tween && GodotObject.IsInstanceValid(tween)) tween.Kill();
            slot.Scale = Vector2.One * SlotScale;
            Hot = hot;
            refresh();
        }
        void Enter(NMerchantSlot _) => SetFocus(true);
        void Leave(NMerchantSlot _) => SetFocus(false);
        slot.Hovered += Enter;
        slot.Unhovered += Leave;
        undo.Remember(slot, () => { slot.Hovered -= Enter; slot.Unhovered -= Leave; });
        Align();
    }

    // A restocked relic resets its hitbox.
    public void Align()
    {
        // The removal slot shows its original cost again on gold changes.
        if (cost.Visible) cost.Hide();
        var size = Vector2.One * SlotScale;
        if (slot.Scale != size) slot.Scale = size;
        var hit = slot.Hitbox;
        var target = eventShop ? FakeShopLayout.Hitbox(index) : Hitbox(index);
        if (hit.Scale != Vector2.One) hit.Scale = Vector2.One;
        if (hit.Size != target.Size) hit.Size = target.Size;
        if (hit.Position != target.Position) hit.Position = target.Position;
    }

    public void ResetFocus() => Hot = false;

    public void Refresh()
    {
        // Keep the last icon for the sold-out marker after the native node is freed.
        if (!Stocked) { Hot = false; return; }
        switch (slot.Entry)
        {
            case MerchantRelicEntry { Model: { } relic } when relic != model:
                Name = relic.Title.GetFormattedText();
                if (eventShop)
                {
                    var holder = slot.GetNode<Control>("RelicHolder");
                    var node = holder.GetChildren().OfType<NRelic>().First(r => !r.IsQueuedForDeletion() && r.Model == relic);
                    var rect = node.Icon.GetRect();
                    if (!rect.HasArea()) throw new InvalidOperationException("Missing event relic bounds");
                    holder.Scale = Vector2.One * (FakeShopLayout.IconSize / (rect.Size.X * SlotScale));
                    holder.Position = -(node.Position + rect.GetCenter()) * holder.Scale;
                    Icon = node.Icon.Texture;
                }
                else Icon = relic.Icon;
                model = relic;
                break;
            case MerchantPotionEntry { Model: { } potion } when potion != model:
                Name = potion.Title.GetFormattedText();
                Icon = potion.Image;
                model = potion;
                break;
        }
    }
}
