using Godot;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.Events.Custom;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;

namespace SpireSelect.Shops;

internal sealed class ShopView(NMerchantInventory screen, bool zh, NFakeMerchant? merchant) : IDisposable
{
    private readonly Restore undo = new();
    private ShopItem[] items = [];
    private TextureRect rug = null!;
    private Control paper = null!;
    private NMerchantDialogue dialogue = null!;
    private RichTextLabel line = null!;
    private Texture2D gold = null!;
    private FakeShopPortrait? portrait;
    private string title = "";
    private string service = "";
    private Vector2 viewport;
    private ShopLayout layout;
    private bool disposed, dirty;
    private float speechAlpha;

    public void Attach()
    {
        rug = screen.GetNode<TextureRect>("SlotsContainer");
        dialogue = screen.GetNode<NMerchantDialogue>("Dialogue");
        line = dialogue.GetNode<RichTextLabel>("DialogueBox/MarginContainer/Text");
        var slots = screen.GetAllSlots().ToArray();
        if (merchant != null)
        {
            if (slots.Length != FakeShopLayout.Count || slots.Any(s => s is not NMerchantRelic))
                throw new InvalidOperationException("Unexpected event shop slots");
            title = new LocString("events", "FAKE_MERCHANT.title").GetFormattedText();
        }
        else if (slots.Length != ShopLayout.Count || slots.Take(7).Any(s => s is not NMerchantCard) ||
            slots.Skip(7).Take(3).Any(s => s is not NMerchantRelic) ||
            slots.Skip(10).Take(3).Any(s => s is not NMerchantPotion) || slots[13] is not NMerchantCardRemoval)
            throw new InvalidOperationException("Unexpected merchant slots");
        else service = new LocString("merchant_room", "MERCHANT.cardRemovalService.title").GetFormattedText();
        gold = slots[0].GetNode<TextureRect>("Cost/TextureRect").Texture
            ?? throw new InvalidOperationException("Missing gold icon");
        items = slots.Select((slot, i) => new ShopItem(slot, i, merchant != null)).ToArray();
        (string, int)[] groups = merchant != null ? [("Relics", FakeShopLayout.Count)] :
            [("CharacterCards", 5), ("ColorlessCards", 2), ("Relics", 3), ("Potions", 3)];
        foreach (var (name, count) in groups)
        {
            var group = rug.GetNode<Control>(name);
            if (group.GetChildCount() != count) throw new InvalidOperationException($"Unexpected {name} count");
            undo.Geometry(group);
            group.Position = Vector2.Zero;
        }
        // Keep the native screen, input blocker, focus owners and back button in their original order.
        // The rug starts off-screen. A mid-session fallback must restore its open pose.
        float stockLeft = rug.Position.X;
        undo.Remember(screen, () =>
        {
            if (!screen.IsOpen) return;
            rug.Position = new(stockLeft, 80);
        });
        undo.Geometry(rug);
        var tint = rug.SelfModulate;
        bool visible = rug.Visible;
        undo.Remember(rug, () => { rug.SelfModulate = tint; rug.Visible = visible; });
        rug.SelfModulate = Colors.Transparent;
        undo.Fade(screen.GetNode<CanvasItem>("MerchantHandContainer"));
        undo.Fade(dialogue.GetNode<Node2D>("DialogueBox"));
        var shade = screen.GetNode<ColorRect>("Backstop");
        var color = shade.Color;
        undo.Remember(shade, () => shade.Color = color);
        shade.Color = Colors.Transparent;
        paper = new Control { Name = "SpireShop", MouseFilter = Control.MouseFilterEnum.Ignore };
        undo.Remember(paper, () => { paper.Draw -= Draw; paper.Hide(); paper.QueueFree(); });
        screen.AddChild(paper);
        if (paper.GetParent() != screen) throw new InvalidOperationException("Cannot attach shop");
        screen.MoveChild(paper, rug.GetIndex());
        paper.Draw += Draw;
        if (merchant != null) portrait = new FakeShopPortrait(merchant, paper);
        foreach (var item in items)
        {
            item.Attach(undo, paper.QueueRedraw);
            var entry = item.Slot.Entry;
            entry.EntryUpdated += Invalidate;
            entry.PurchaseCompleted += Bought;
            undo.Remember(screen, () => { entry.EntryUpdated -= Invalidate; entry.PurchaseCompleted -= Bought; });
        }
        var player = screen.Inventory!.Player;
        player.GoldChanged += Invalidate;
        undo.Remember(screen, () => player.GoldChanged -= Invalidate);
        screen.InventoryClosed += Close;
        screen.TreeExiting += Exit;
        undo.Remember(screen, () => { screen.InventoryClosed -= Close; screen.TreeExiting -= Exit; });
        var tree = screen.GetTree();
        tree.ProcessFrame += Update;
        undo.Remember(tree, () => tree.ProcessFrame -= Update);
        RenderingServer.FramePreDraw += Align;
    }

    public void Show()
    {
        foreach (var item in items) item.ResetFocus();
        rug.Show();
        paper.Show();
        Arrange();
        rug.Position = layout.Origin;
        Refresh();
    }

    private void Close()
    {
        rug.Hide();
        paper.Hide();
    }

    private void Arrange()
    {
        viewport = screen.Size;
        if (viewport.X <= 0 || viewport.Y <= 0) throw new InvalidOperationException("Missing shop viewport");
        layout = ShopLayout.Fit(viewport, merchant == null);
        paper.Size = viewport;
        portrait?.Arrange(layout);
        rug.Scale = Vector2.One * layout.Scale;
        paper.QueueRedraw();
    }

    private void Invalidate() => dirty = true;
    private void Bought(PurchaseStatus _, MerchantEntry entry) => Invalidate();

    private void Refresh()
    {
        dirty = false;
        int stock = 0;
        foreach (var item in items)
        {
            item.Refresh();
            if (item.Stocked) stock |= 1 << item.Index;
        }
        // The game rebuilds its three-row navigation on purchase. Rebind after it finishes.
        foreach (var item in items)
        {
            if (!item.Stocked) continue;
            NodePath Next(Side side) => items[merchant == null
                ? ShopLayout.Neighbor(item.Index, side, stock)
                : FakeShopLayout.Neighbor(item.Index, side, stock)].Slot.GetPath();
            item.Slot.FocusNeighborLeft = Next(Side.Left);
            item.Slot.FocusNeighborRight = Next(Side.Right);
            item.Slot.FocusNeighborTop = Next(Side.Top);
            item.Slot.FocusNeighborBottom = Next(Side.Bottom);
        }
        paper.QueueRedraw();
    }

    private void Update()
    {
        if (disposed || !screen.IsOpen) return;
        try
        {
            portrait?.EnsureReady();
            if (viewport != screen.Size) Arrange();
            if (dirty) Refresh();
            float alpha = dialogue.Modulate.A;
            if (alpha != speechAlpha)
            {
                speechAlpha = alpha;
                paper.QueueRedraw();
            }
        }
        catch (Exception error) { ShopPatch.Release(screen, error); }
    }

    // The game's off-screen tweens run after ProcessFrame. Keep the actual hit
    // targets and artwork aligned even when a tween is interrupted by closing or resizing.
    private void Align()
    {
        if (disposed || !screen.IsOpen) return;
        try
        {
            if (rug.Position != layout.Origin) rug.Position = layout.Origin;
            foreach (var item in items) item.Align();
        }
        catch (Exception error) { ShopPatch.Release(screen, error); }
    }

    private void Draw()
    {
        if (disposed) return;
        try
        {
            ShopPaint.Background(paper, layout);
            if (merchant != null)
            {
                ShopPaint.EventShelf(paper, title, zh);
                foreach (var item in items) ShopPaint.EventRelic(paper, item, gold, zh);
                if (speechAlpha > 0) ShopPaint.EventSpeech(paper, line.GetParsedText(), speechAlpha);
                return;
            }
            ShopPaint.Shelf(paper, layout, zh);
            foreach (var item in items) ShopPaint.Product(paper, item, gold, service, zh);
            if (speechAlpha > 0) ShopPaint.Speech(paper, line.GetParsedText(), speechAlpha);
        }
        catch (Exception error) { ShopPatch.Release(screen, error); }
    }

    private void Exit() => ShopPatch.Release(screen);

    public void Dispose()
    {
        disposed = true;
        RenderingServer.FramePreDraw -= Align;
        undo.Dispose();
    }
}
