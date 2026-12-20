using Godot;

namespace SpireSelect;

// Store only the presentation properties this mod changes. No selections or game state.
internal sealed class Restore : IDisposable
{
    private readonly Stack<Action> actions = new();

    // Static event handlers must be removed even when their view has already been freed.
    public void Remember(Action restore) => actions.Push(restore);

    public void Remember(GodotObject owner, Action restore) =>
        actions.Push(() => { if (GodotObject.IsInstanceValid(owner)) restore(); });

    public void Geometry(Control node)
    {
        var position = node.Position;
        var size = node.Size;
        var scale = node.Scale;
        var pivot = node.PivotOffset;
        Remember(node, () =>
        {
            node.PivotOffset = pivot;
            node.Scale = scale;
            node.Size = size;
            node.Position = position;
        });
    }

    public void Fade(CanvasItem node)
    {
        var color = node.Modulate;
        Remember(node, () => node.Modulate = color);
        node.Modulate = new Color(1, 1, 1, 0);
    }

    public void Dispose()
    {
        while (actions.TryPop(out var action))
        {
            try { action(); }
            catch (Exception e) { GD.PushWarning($"[Endfield-UI] Restore: {e.GetType().Name}"); }
        }
    }
}
