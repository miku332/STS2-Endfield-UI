using Godot;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Nodes.Events.Custom;

namespace SpireSelect.Shops;

// Share only the game-owned skeleton. The room's button, targeting and combat visual stay in place.
internal sealed class FakeShopPortrait
{
    private readonly Node2D sprite;
    private int waiting;
    private bool ready;

    public FakeShopPortrait(NFakeMerchant room, Control paper)
    {
        var source = room.MerchantButton.GetNode<Node2D>("MerchantVisual");
        if (!source.IsClass("SpineSprite") || source.Get("skeleton_data_res").AsGodotObject() is not Resource skeleton)
            throw new InvalidOperationException("Missing merchant skeleton");
        sprite = ClassDB.Instantiate("SpineSprite").As<Node2D>();
        paper.AddChild(sprite);
        sprite.Set("skeleton_data_res", skeleton);
    }

    public void Arrange(ShopLayout layout)
    {
        // The idle skeleton is centred 24 units left and 365 units above the origin.
        const float scale = 356f / 656;
        sprite.Position = layout.Origin + (new Vector2(324, 574) + new Vector2(24, 365) * scale) * layout.Scale;
        sprite.Scale = Vector2.One * (scale * layout.Scale);
    }

    public void EnsureReady()
    {
        if (ready) return;
        var spine = new MegaSprite(sprite);
        if (!spine.IsAnimationStateReady())
        {
            if (++waiting > 60) throw new InvalidOperationException("Merchant portrait did not initialize");
            return;
        }
        if (!spine.HasAnimation("idle_loop")) throw new InvalidOperationException("Missing merchant pose");
        spine.GetAnimationState().SetAnimation("idle_loop");
        ready = true;
    }
}
