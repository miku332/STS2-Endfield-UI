using Godot;
using MegaCrit.Sts2.Core.Nodes.CommonUi;

namespace SpireSelect.TopBar;

internal static class BlitzRoute
{
    // Only replace the native black tints. Keep hidden or custom-colored art intact.
    public static Color Tint(Color original, bool outline)
    {
        // The outline uses 64/255 in the scene, while CreatePath assigns 50% black.
        var native = new Color(0, 0, 0, outline ? 64f / 255 : .5f);
        if (!original.IsEqualApprox(native)) return original;
        return new Color(1, 1, 1, outline ? .36f : .74f);
    }

    public static void Attach(NBlitzTopBarMap map, Restore lifetime)
    {
        var paths = map.GetNodeOrNull<Control>("%BlitzMapPaths");
        var points = map.GetNodeOrNull<Control>("%BlitzMapPoints");
        if (paths == null || points == null) return;

        var colors = new Restore();
        bool pending = false, stopped = false;
        void Apply(TextureRect image, bool outline)
        {
            var original = image.Modulate;
            var tint = Tint(original, outline);
            if (original == tint) return;
            colors.Remember(image, () => { if (image.Modulate == tint) image.Modulate = original; });
            image.Modulate = tint;
        }

        void Refresh()
        {
            pending = false;
            if (stopped) return;
            colors.Dispose();
            if (!GodotObject.IsInstanceValid(paths) || !GodotObject.IsInstanceValid(points)) return;
            try
            {
                foreach (var node in paths.GetChildren())
                    if (node is TextureRect dot && !dot.IsQueuedForDeletion())
                        Apply(dot, false);
                foreach (var node in points.GetChildren())
                    if (node is NBlitzTopBarMapPoint point && !point.IsQueuedForDeletion() &&
                        point.GetNodeOrNull<TextureRect>("%Outline") is { } outline)
                        Apply(outline, true);
            }
            catch (Exception e)
            {
                stopped = true;
                colors.Dispose();
                GD.PushWarning($"[Endfield-UI] Original blitz route retained: {e.GetType().Name}");
            }
        }

        // CreatePath sets Modulate after adding each dot. Wait for the whole map rebuild.
        void Schedule()
        {
            if (pending || stopped) return;
            pending = true;
            Callable.From(Refresh).CallDeferred();
        }
        paths.ChildOrderChanged += Schedule;
        lifetime.Remember(paths, () => paths.ChildOrderChanged -= Schedule);
        points.ChildOrderChanged += Schedule;
        lifetime.Remember(points, () => points.ChildOrderChanged -= Schedule);
        lifetime.Remember(map, () => { stopped = true; colors.Dispose(); });
        Schedule();
    }
}
