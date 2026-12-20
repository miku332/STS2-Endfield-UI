using Godot;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Monsters;

namespace SpireSelect.Modes;

internal readonly record struct BestiaryPortrait(Vector2 Scale, Vector2 Position)
{
    public static readonly Vector2 TileSize = new(84, 78);

    // The click target can exclude limbs or cover an entirely different pose.
    public static BestiaryPortrait? Fit(Rect2 bounds, Vector2 sourceScale)
    {
        var size = bounds.Size * sourceScale.Abs();
        if (!bounds.IsFinite() || !size.IsFinite() || size.X <= 0 || size.Y <= 0) return null;
        var scale = sourceScale * Math.Min(71 / size.X, 66 / size.Y);
        var position = TileSize / 2 - bounds.GetCenter() * scale;
        return scale.IsFinite() && position.IsFinite() ? new(scale, position) : null;
    }

    // These native skin selectors depend on random rolls, a live creature slot or run RNG.
    // Use one complete, stable variant when scrolling, without changing any game state.
    public static string[] Parts(Type type)
    {
        if (type == typeof(CubexConstruct)) return ["diamondeye", "moss2"];
        if (type == typeof(KinFollower)) return ["hair_1"];
        if (type == typeof(PhantasmalGardener)) return ["short"];
        if (type == typeof(ScrollOfBiting)) return ["skin1"];
        if (type == typeof(Toadpole)) return ["eye1", "pattern1"];
        if (type == typeof(ToughEgg)) return ["egg1"];
        if (type == typeof(TwoTailedRat)) return ["barnacles1", "head1"];
        return [];
    }

    public static bool Pose(MonsterModel model, MegaSprite spine, MegaSkeleton skeleton, MegaAnimationState state)
    {
        string idle = model switch
        {
            ToughEgg => "egg_idle_loop",
            FatGremlin or SneakyGremlin => "awake_loop",
            TestSubject => "idle_loop1",
            FakeMerchantMonster => "combat_idle_loop",
            _ => "idle_loop"
        };
        using var data = skeleton.GetData();
        if (!data.HasAnimation(idle)) return false;
        var parts = Parts(model.GetType());
        if (parts.Length > 0)
        {
            var skin = spine.NewSkin("portrait");
            foreach (var part in parts)
            {
                using var layer = data.FindSkin(part);
                if (layer == null) return false;
                skin.AddSkin(layer);
            }
            skeleton.SetSkin(skin);
            skeleton.SetSlotsToSetupPose();
        }
        else if (model.GetType().Assembly == typeof(MonsterModel).Assembly)
        {
            model.SetupSkins(spine, skeleton);
            model.OnPhobiaModeToggled(false, spine, skeleton);
        }
        state.SetAnimation(idle);
        state.SetTimeScale(0);
        state.Apply(skeleton);
        return true;
    }
}
