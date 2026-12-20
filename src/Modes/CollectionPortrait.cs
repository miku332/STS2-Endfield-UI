using Godot;
using MegaCrit.Sts2.Core.Models;
using SpireSelect.Selection;

namespace SpireSelect.Modes;

// Own only the preview instance. Never move a character out of the actual selection screen.
internal sealed class CollectionPortrait : IDisposable
{
    private readonly Portrait portrait = new();
    private CharacterModel? current;
    private readonly Control stage = new()
    {
        ClipContents = true, MouseFilter = Control.MouseFilterEnum.Ignore,
        MouseBehaviorRecursive = Control.MouseBehaviorRecursiveEnum.Disabled
    };
    public bool Empty => stage.GetChildCount() == 0;
    public bool Visible { set => stage.Visible = value; }

    public CollectionPortrait(Control canvas)
    {
        stage.Name = "CollectionPortrait";
        canvas.AddChild(stage);
    }

    public void SetBounds(Rect2 box)
    {
        stage.Position = box.Position;
        if (stage.Size.IsEqualApprox(box.Size)) return;
        stage.Size = box.Size;
        if (!Empty) FitPortrait(stage.GetChild<Control>(0));
    }

    public void Align(Vector2 center, float scale)
    {
        if (!stage.Visible || current == null || Empty) return;
        try { portrait.Update(stage, current.Id.Entry, stage.Position + center, scale); }
        catch (Exception error)
        {
            Clear();
            stage.GetParent<Control>().QueueRedraw();
            GD.PushWarning($"[Endfield-UI] Collection portrait: {error.GetType().Name}");
        }
    }

    public void Dispose() => portrait.Dispose();

    private void Clear()
    {
        portrait.Dispose();
        foreach (var child in stage.GetChildren())
        {
            stage.RemoveChild(child);
            child.QueueFree();
        }
    }

    // Unrecognized scenes retain their entire composition. Portrait.Update frames known Spine art.
    private void FitPortrait(Control scene)
    {
        scene.PivotOffset = Vector2.Zero;
        var size = scene.Size.X > 0 && scene.Size.Y > 0 ? scene.Size : new Vector2(1920, 1080);
        float fit = Math.Min(stage.Size.X / size.X, stage.Size.Y / size.Y);
        scene.Scale = Vector2.One * fit;
        scene.Position = (stage.Size - size * fit) / 2;
    }

    public void Show(CharacterModel model)
    {
        if (current == model) return;
        Clear();
        current = model;
        Node? root = null;
        try
        {
            var path = model.CharacterSelectBg;
            if (!ResourceLoader.Exists(path)) return;
            root = ResourceLoader.Load<PackedScene>(path)?.Instantiate();
            if (root is not Control scene) return;
            stage.AddChild(scene);
            root = null;
            FitPortrait(scene);
        }
        catch (Exception error)
        {
            Clear();
            GD.PushWarning($"[Endfield-UI] Collection portrait: {error.GetType().Name}");
        }
        finally { root?.Free(); }
    }
}
