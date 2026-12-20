using Godot;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;

namespace SpireSelect.Selection;

// Coordinates in the original 0.115.0 Spine artwork, before the scene's scale.
// Keep the whole scene together so attachments and the Regent's hover areas follow it.
internal sealed class Portrait : IDisposable
{
    private sealed record Framing(float Center, float Top, float Scale, params string[] Background);
    private static readonly Dictionary<string, Framing> Frames = new()
    {
        ["IRONCLAD"] = new(3297, -16, .429f, "bg", "fire"),
        ["SILENT"] = new(3200, 0, .397f),
        ["DEFECT"] = new(3560, 0, .39f, "backgroundbottom", "backgroundtop"),
        ["NECROBINDER"] = new(3230, -15, .394f),
        ["REGENT"] = new(3300, 0, .39f, "Layer 5"),
        ["FOOL"] = new(440, -1190, .39f)
    };

    // Optional on replacement skins. Only the original base layer is required for framing.
    private static readonly string[] RegentScenery =
    [
        "swirls", "stars_a", "stars_b", "stars_c", "stars_d", "stars_e", "stars_f", "stars_g", "stars_h",
        "spheric guardian", "snecko", "amogus", "sentry", "shapes", "deca", "cultist",
        "guardian_outline", "snecko_outline", "amogus_outline", "sentry_outline", "shapes_outline",
        "deca_outline", "cultist_outline"
    ];

    private readonly Restore restore = new();
    private readonly List<(MegaSlot Slot, Color Original)> layers = new();
    private Control? current;
    private Node2D? sprite;
    private Framing? frame;
    private bool ready, followsAnimation;

    private bool TrackLayer(MegaSkeleton skeleton, string name)
    {
        var slot = skeleton.FindSlot(name);
        if (slot == null) return false;
        if (!slot.BoundObject.HasMethod("get_color") || !slot.BoundObject.HasMethod("set_color"))
        {
            slot.Dispose();
            return false;
        }
        layers.Add((slot, slot.BoundObject.Call("get_color").AsColor()));
        return true;
    }

    private void HideLayers()
    {
        foreach (var layer in layers)
            layer.Slot.BoundObject.Call("set_color", new Color(1, 1, 1, 0));
    }

    // Spine rewrites star alpha after the selection screen's _Process. Apply the mask
    // after animation and skin changes, before the sprite builds its meshes.
    private void FollowRegent(MegaSprite wrapper, Node2D owner)
    {
        foreach (var signal in owner.GetSignalList())
        {
            if (signal["name"].AsString() != "before_world_transforms_change") continue;
            var count = signal["args"].AsGodotArray().Count;
            if (count > 1) return;
            var callback = count == 0 ? Callable.From(HideLayers) : Callable.From<Variant>(_ => HideLayers());
            if (wrapper.ConnectBeforeWorldTransformsChange(callback) == Error.Ok)
            {
                followsAnimation = true;
                restore.Remember(owner, () => wrapper.DisconnectBeforeWorldTransformsChange(callback));
            }
            return;
        }
    }

    public void Update(Control container, string character, Vector2 center, float scale)
    {
        var scene = container.GetChildCount() == 1 ? container.GetChild<Control>(0) : null;
        if (scene != current)
        {
            Dispose();
            if (scene == null) return;
            current = scene;
            if (scene.SceneFilePath.EndsWith("/char_select_bg_random_character.tscn"))
            {
                restore.Fade(scene);
                return;
            }
            // Only change recognized original art. Other mods can supply their own scenes.
            if (!Frames.TryGetValue(character, out frame) ||
                !scene.SceneFilePath.EndsWith($"/char_select_bg_{character.ToLowerInvariant()}.tscn")) return;
            sprite = scene.GetNodeOrNull<Node2D>("SpineSprite");
            if (sprite == null || !sprite.IsClass("SpineSprite")) { sprite = null; return; }
        }
        if (sprite == null || scene == null || frame == null) return;
        if (!ready)
        {
            // The skeleton is created asynchronously. Do not hide the old artwork while waiting.
            // MegaSprite.Dispose would dispose the game-owned sprite itself.
            var wrapper = new MegaSprite(sprite);
            using var skeleton = wrapper.GetSkeleton();
            if (skeleton == null) return;
            foreach (var name in frame.Background)
            {
                if (TrackLayer(skeleton, name)) continue;
                Dispose();
                current = scene;
                return;
            }
            if (character == "REGENT")
            {
                foreach (var name in RegentScenery) TrackLayer(skeleton, name);
                FollowRegent(wrapper, sprite);
            }
            restore.Geometry(scene);
            foreach (var child in scene.GetChildren())
                if (child is TextureRect or CpuParticles2D or GpuParticles2D)
                    restore.Fade((CanvasItem)child);
            scene.PivotOffset = Vector2.Zero;
            ready = true;
            HideLayers();
        }
        else if (!followsAnimation) HideLayers();
        var factor = frame.Scale * scale / (container.Scale.X * sprite.Scale.X);
        var targetScale = Vector2.One * factor;
        if (!scene.Scale.IsEqualApprox(targetScale)) scene.Scale = targetScale;
        var targetPosition = container.GetTransform().AffineInverse() * center -
            (sprite.Position + new Vector2(frame.Center, frame.Top) * sprite.Scale) * factor;
        if (!scene.Position.IsEqualApprox(targetPosition)) scene.Position = targetPosition;
    }

    public void Dispose()
    {
        restore.Dispose();
        foreach (var (slot, original) in layers)
        {
            if (GodotObject.IsInstanceValid(current) && GodotObject.IsInstanceValid(slot.BoundObject))
                slot.BoundObject.Call("set_color", original);
            slot.Dispose();
        }
        layers.Clear();
        current = null;
        sprite = null;
        frame = null;
        followsAnimation = false;
        ready = false;
    }
}
