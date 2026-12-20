using Godot;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Rewards;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;

namespace SpireSelect.Rewards;

internal sealed class RewardsView(NRewardsScreen screen, bool zh, bool eventRewards)
{
    private readonly Restore undo = new();
    private readonly List<Action> refresh = new();
    private bool stopped;

    public void AttachProceed()
    {
        var button = screen.GetNode<NProceedButton>("ProceedButton");
        var label = button.GetNode<Label>("Image/Label");
        Hide(button.GetNode<Control>("Image"));
        Watch(button, state => RewardPaint.Proceed(button, label.Text, state, zh));
        screen.TreeExiting += undo.Dispose;
        undo.Remember(screen, () => screen.TreeExiting -= undo.Dispose);
    }

    public void AttachRows()
    {
        var window = screen.GetNode<Control>("Rewards");
        var header = screen.GetNode<Label>("%HeaderLabel");
        var mask = screen.GetNode<TextureRect>("%RewardContainerMask");
        var list = screen.GetNode<VBoxContainer>("%RewardsContainer");
        var scroll = screen.GetNode<Control>("%Scrollbar");
        if (list.GetParent() != mask || !mask.ClipContents || !Mathf.IsEqualApprox(list.Size.X, 402f))
            throw new InvalidOperationException("Unexpected rewards list layout");
        foreach (var row in list.GetChildren())
        {
            if (row is not NRewardButton { Reward: { } reward } button ||
                RewardLayout.Category(reward.GetType()) is not { } category ||
                button.CustomMinimumSize != new Vector2(402, 86) || button.GetNode<Control>("Icon").GetChildCount() == 0)
                throw new InvalidOperationException("Unsupported reward row");
            var text = button.GetNode<RichTextLabel>("LabelContainer/Label").GetParsedText().Replace('\n', ' ').Trim();
            if (text.Length == 0) throw new InvalidOperationException("Missing reward description");
            undo.Fade(button.GetNode<Control>("Background"));
            undo.Fade(button.GetNode<Control>("LabelContainer"));
            Hide(button.GetNode<Control>("SelectionReticle"));
            RewardsPatch.Mark(button, undo);
            Watch(button, state => RewardPaint.Row(button, category, text, state));
        }

        // The mask texture doubles as the old panel. Keep rectangular clipping for scrolling.
        undo.Fade(window.GetNode<Control>("Background"));
        undo.Geometry(mask);
        var clip = mask.ClipChildren;
        var tint = mask.SelfModulate;
        undo.Remember(mask, () => { mask.ClipChildren = clip; mask.SelfModulate = tint; });
        mask.ClipChildren = 0;
        mask.SelfModulate = Colors.Transparent;
        mask.PivotOffset = Vector2.Zero;
        mask.Scale = Vector2.One * RewardLayout.Zoom;
        mask.Position = RewardLayout.MaskPosition(list.Position);
        var gap = list.GetThemeConstant("separation");
        undo.Remember(list, () => list.AddThemeConstantOverride("separation", gap));
        list.AddThemeConstantOverride("separation", RewardLayout.Gap);
        AttachScrollbar(scroll, list);
        if (eventRewards) AttachBackdrop();
        Paint(window, () => window.RoomHeader(RewardLayout.Header, header.Text, RewardLayout.Subtitle(eventRewards), zh));
        var tree = screen.GetTree();
        tree.ProcessFrame += Step;
        undo.Remember(tree, () => tree.ProcessFrame -= Step);
        Step();
        if (!stopped) GD.Print($"[Endfield-UI] {(eventRewards ? "Event" : "Combat")} rewards UI attached");
    }

    private void AttachScrollbar(Control scroll, Control list)
    {
        undo.Geometry(scroll);
        if (scroll is not NScrollbar bar || bar.GetNodeOrNull<TextureRect>("Handle") is not { } grip ||
            bar.GetNodeOrNull<TextureRect>("TrackBody") is not { } body ||
            bar.GetNodeOrNull<TextureRect>("TrackTop") is not { } top ||
            bar.GetNodeOrNull<TextureRect>("TrackBot") is not { } bottom)
        {
            scroll.Position += new Vector2(23, -25);
            return;
        }

        bar.Size = RewardLayout.Track.Size;
        bar.Position = RewardLayout.Track.Position;
        undo.Fade(body);
        undo.Fade(top);
        undo.Fade(bottom);
        bool held = false;
        void Press(InputEvent _) => held = true;
        void Release(InputEvent _) => held = false;
        bar.MousePressed += Press;
        bar.MouseReleased += Release;
        undo.Remember(bar, () => { bar.MousePressed -= Press; bar.MouseReleased -= Release; });
        // Follow the same eased position before and after release, even when the list shrinks.
        refresh.Add(DarkScrollbar.Attach(bar, grip, undo,
            () => RewardLayout.ScrollRatio(list.Position.Y, list.Size.Y),
            () => held && (Input.IsMouseButtonPressed(MouseButton.Left) || Input.IsMouseButtonPressed(MouseButton.Right)), Fail));
    }

    private void AttachBackdrop()
    {
        // Keep the stack's backstop untouched. A card picker can take it away and return it.
        if (screen.GetParent() is not NOverlayStack stack ||
            stack.GetNodeOrNull<ColorRect>("OverlayBackstop") is not { Material: null } shade) return;
        var layer = new Control { MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
        screen.AddChild(layer);
        undo.Remember(layer, () => { layer.Hide(); layer.QueueFree(); });
        screen.MoveChild(layer, 0);
        layer.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var blur = new ColorRect { MouseFilter = Control.MouseFilterEnum.Ignore };
        layer.AddChild(blur);
        blur.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        if (Backdrop.Frost(blur, 1, undo) is not { } material) return;
        float last = -1;
        // Push changes the active overlay after _Ready. Read the final stack and fade before drawing.
        void SyncBackdrop()
        {
            try
            {
                float fade = stack.Peek() == screen ? shade.Modulate.A : 0;
                if (Mathf.IsEqualApprox(last, fade)) return;
                last = fade;
                layer.Visible = fade > 0;
                layer.Modulate = new Color(Colors.White, fade);
                material.SetShaderParameter("light", RewardLayout.EventLight(shade.Color.A * fade));
            }
            catch (Exception error) { Fail(error); }
        }
        RenderingServer.FramePreDraw += SyncBackdrop;
        undo.Remember(() => RenderingServer.FramePreDraw -= SyncBackdrop);
    }

    private void Hide(Control node)
    {
        var visible = node.Visible;
        undo.Remember(node, () => node.Visible = visible);
        node.Hide();
    }

    private void Watch(NButton button, Action<RewardState> draw)
    {
        RewardState state = default;
        Paint(button, () => draw(state));
        refresh.Add(() =>
        {
            if (!GodotObject.IsInstanceValid(button) || !button.IsInsideTree() || button.IsQueuedForDeletion()) return;
            bool hot = button.IsEnabled && ButtonPatch.Focused(button);
            var next = new RewardState(button.IsEnabled, hot, hot && ButtonPatch.Pressed(button),
                button is NProceedButton { IsSkip: true });
            if (next == state) return;
            state = next;
            button.QueueRedraw();
        });
    }

    private void Step()
    {
        if (stopped) return;
        try { foreach (var update in refresh) update(); }
        catch (Exception error) { Fail(error); }
    }

    private void Paint(Control node, Action paint)
    {
        void Draw()
        {
            if (stopped) return;
            try { paint(); }
            catch (Exception error) { Fail(error); }
        }
        node.Draw += Draw;
        undo.Remember(node, () => { node.Draw -= Draw; node.QueueRedraw(); });
        node.QueueRedraw();
    }

    public void Fail(Exception error)
    {
        stopped = true;
        undo.Dispose();
        GD.PushWarning($"[Endfield-UI] Original {(eventRewards ? "event" : "combat")} rewards UI retained: {error.GetType().Name}");
    }
}
