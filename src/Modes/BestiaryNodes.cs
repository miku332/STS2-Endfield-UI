using Godot;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Nodes.Screens.Bestiary;
using MegaCrit.Sts2.Core.Saves;

namespace SpireSelect.Modes;

internal sealed partial class BestiaryView
{
    private readonly Dictionary<Row, Control?> portraits = [];
    private readonly Dictionary<Row, (Node2D Sprite, int Age)> waiting = [];

    // A bare sprite shares the game's skeleton resource. Never enter a second creature,
    // its combat scripts, sound or particles into the scene tree for a list portrait.
    private Control? CreatePortrait(Row row)
    {
        var model = row.Button.Entry.monsterModel;
        if (model == null || SaveManager.Instance.PrefsSave.PhobiaMode) return null;
        var source = model.CreateVisuals();
        try
        {
            var body = source.GetNodeOrNull<Node2D>("%Visuals");
            if (body == null || body.GetClass() != "SpineSprite") return null;
            // The egg is drawn by a second Spine sprite. Keep only its script-free slot.
            var slot = model is BowlbugEgg ? body.GetNodeOrNull<Node2D>("CocoonSlotNode") : null;
            if (model is BowlbugEgg && (slot == null || slot.GetClass() != "SpineSlotNode" ||
                slot.GetChildCount() != 1 || slot.GetScript().AsGodotObject() != null ||
                slot.GetNodeOrNull<Node2D>("Cocoon") is not { } egg || egg.GetClass() != "SpineSprite" ||
                egg.GetChildCount() != 0 || egg.GetScript().AsGodotObject() != null)) return null;
            var skeleton = body.Get("skeleton_data_res");
            if (skeleton.AsGodotObject() == null) return null;
            var tile = new Control { Size = BestiaryPortrait.TileSize, ClipContents = true, MouseFilter = Control.MouseFilterEnum.Ignore };
            art.AddChild(tile);
            try
            {
                var sprite = ClassDB.Instantiate("SpineSprite").As<Node2D>();
                tile.AddChild(sprite);
                sprite.Modulate = new Color(Colors.White, 0);
                sprite.Scale = body.Scale;
                sprite.Set("skeleton_data_res", skeleton);
                if (slot != null)
                {
                    body.RemoveChild(slot);
                    sprite.AddChild(slot);
                }
                waiting.Add(row, (sprite, 0));
                return tile;
            }
            catch { tile.QueueFree(); throw; }
        }
        finally { source.Free(); }
    }

    private bool PreparePortrait(Row row, Node2D sprite, int age)
    {
        var spine = new MegaSprite(sprite);
        using var skeleton = spine.GetSkeleton();
        if (age >= 0)
        {
            var egg = sprite.GetNodeOrNull<Node2D>("CocoonSlotNode/Cocoon");
            var nested = egg == null ? null : new MegaSprite(egg);
            using var state = spine.TryGetAnimationState();
            using var eggState = nested?.TryGetAnimationState();
            if (skeleton == null || state == null || (nested != null && eggState == null))
            {
                if (age >= 60) return false;
                waiting[row] = (sprite, age + 1);
                return true;
            }
            if (row.Button.Entry.monsterModel is not { } model ||
                !BestiaryPortrait.Pose(model, spine, skeleton, state)) return false;
            eggState?.SetTimeScale(0);
            // Wait for Spine to update the world transforms before measuring the attached art.
            waiting[row] = (sprite, -1);
            return true;
        }
        if (skeleton == null || BestiaryPortrait.Fit(skeleton.GetBounds(), sprite.Scale) is not { } fit) return false;
        sprite.Scale = fit.Scale;
        sprite.Position = fit.Position;
        sprite.Modulate = Colors.White;
        waiting.Remove(row);
        return true;
    }

    private void UpdatePortraits(float offset)
    {
        foreach (var (row, (sprite, age)) in waiting.ToArray())
        {
            try { if (PreparePortrait(row, sprite, age)) continue; }
            catch (Exception e) { GD.PushWarning($"[Endfield-UI] Bestiary pose: {e.GetType().Name}"); }
            waiting.Remove(row);
            portraits[row]?.QueueFree();
            portraits[row] = null;
            art.QueueRedraw();
        }
        int budget = 1;
        foreach (var row in rows)
        {
            if (!row.Button.IsDiscovered) continue;
            float top = row.Box.Position.Y - offset;
            if (top < -450 || top > Page.Sidebar.Size.Y + 366)
            {
                if (portraits.Remove(row, out var old) && old != null)
                {
                    waiting.Remove(row);
                    old.Visible = false;
                    old.QueueFree();
                }
                continue;
            }
            if (top < -84 || top > Page.Sidebar.Size.Y || portraits.ContainsKey(row) || budget == 0) continue;
            budget--;
            try { portraits[row] = CreatePortrait(row); }
            catch (Exception e)
            {
                portraits[row] = null;
                GD.PushWarning($"[Endfield-UI] Bestiary portrait: {e.GetType().Name}");
            }
            art.QueueRedraw();
        }
    }

    // Containers re-sort their children and the native panel tween moves every frame.
    // Fit the final clickable rectangle even when it has a larger minimum size.
    private void Fit(Control node, Rect2 box, Vector2 parent)
    {
        node.PivotOffset = Vector2.Zero;
        var size = box.Size * layout.Page.Scale;
        var actual = size.Max(node.GetCombinedMinimumSize());
        if (!node.Size.IsEqualApprox(actual)) node.Size = actual;
        var scale = size / node.Size;
        if (!node.Scale.IsEqualApprox(scale)) node.Scale = scale;
        var position = box.Position * layout.Page.Scale - parent;
        if (!node.Position.IsEqualApprox(position)) node.Position = position;
    }

    private Control? holder;

    protected override void AlignContent()
    {
        float scale = layout.Page.Scale;
        if (measured != content.Size.Y)
        {
            measured = content.Size.Y;
            scroll.UpdatePadding(0, Math.Max(scroll.Size.Y, height * scale) - measured);
            dirty = true;
        }
        if (dirty)
        {
            dirty = false;
            foreach (var row in rows) Fit(row.Button, row.Box, list.Position);
        }
        foreach (var (row, tile) in portraits)
        {
            if (tile == null) continue;
            float y = row.Box.Position.Y + content.Position.Y / scale;
            tile.Visible = y >= -84 && y <= Page.Sidebar.Size.Y;
            if (tile.Visible) tile.Position = new(row.Box.Position.X + 9, y + 3);
        }
        Fit(mode, Page.Mode(!stats.Visible), Vector2.Zero);
        if (stats.Visible)
        {
            var origin = filters[0].GetParent<Control>().GlobalPosition - book.GlobalPosition;
            for (int i = 0; i < filters.Length; i++) Fit(filters[i], Page.Filter(i, filters.Length), origin);
        }
        else
        {
            var origin = moveList.GlobalPosition - book.GlobalPosition;
            for (int i = 0; i < actions.Length; i++)
                if (GodotObject.IsInstanceValid(actions[i])) Fit(actions[i], Page.Move(i, actions.Length), origin);
        }
        // Resize the parent, leaving the game's shake target and animation transforms intact.
        float zoom = 1;
        if (book.Layout is NBestiaryLayoutDefault single && single.GetCreatures().FirstOrDefault() is { } creature)
        {
            zoom = Page.Zoom(creature.Hitbox.Size);
        }
        else if (book.Layout is NBestiaryLayoutKaiserCrab) zoom = .65f;
        else if (book.Layout is NBestiaryLayoutDecimillipede) zoom = .77f;
        var size = Page.Stage.Size / zoom;
        stage.Scale = Vector2.One * (scale * zoom);
        stage.Size = size;
        stage.Position = Page.Stage.Position * scale;
        if (book.Layout is NBestiaryLayoutDefault layoutNode)
        {
            var visuals = layoutNode.GetNode<Control>("MonsterVisuals");
            if (holder != visuals)
            {
                holder = visuals;
                restore.Geometry(holder);
            }
            holder.Position = (size - holder.Size) / 2;
        }
    }
}
