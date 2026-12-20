using Godot;
using MegaCrit.Sts2.Core.Nodes.Screens.GameOverScreen;
using static SpireSelect.UiTheme;

namespace SpireSelect.Results;

internal sealed partial class ResultView(Restore undo, bool zh, bool won)
{
    public void Attach(NGameOverScreen screen, string? encounter)
    {
        var ui = screen.GetNode<Control>("%Ui");
        var banner = screen.GetNode<Control>("%Banner");
        var title = banner.GetNode<Label>("Label").Text;
        var source = screen.GetNode<RichTextLabel>(won ? "%VictoryDamageLabel" : "%DeathQuoteLabel");
        var button = screen.GetNode<NGameOverContinueButton>("%ContinueButton");
        var image = button.GetNode<TextureRect>("Image");
        var label = button.GetNode<Label>("Label");
        var hint = button.GetNode<Control>("HotkeyIcon");
        var text = won || string.IsNullOrWhiteSpace(encounter) ? source.Text : encounter;
        if (!Mathf.IsEqualApprox(button.Size.X, ResultPaint.ButtonArt.X) || button.GetParent() != ui || banner.GetParent() != ui || !banner.Visible ||
            string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(text) ||
            string.IsNullOrWhiteSpace(label.Text) || !source.BbcodeEnabled)
            throw new InvalidOperationException("Unexpected game over layout");

        var shade = Shade(screen.GetNode<ColorRect>("%Backstop"));
        var body = Add(ui, new RichTextLabel
        {
            Name = "SpireResultMessage", BbcodeEnabled = true, ScrollActive = false,
            HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomEffects = source.CustomEffects, Modulate = Colors.Transparent
        });
        body.AddThemeFontOverride("normal_font", Shared.Body);
        body.AddThemeFontOverride("bold_font", Shared.Number);
        body.AddThemeColorOverride("default_color", Paper);
        body.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, .55f));
        body.AddThemeConstantOverride("line_separation", 4);
        body.Text = ResultPaint.Message(text);

        void Arrange()
        {
            var box = ResultPaint.Body(ui.Size);
            body.Size = box.Size;
            body.Position = box.Position;
            for (int size = zh ? (won ? 24 : 25) : 22; size >= 17; size--)
            {
                body.AddThemeFontSizeOverride("normal_font_size", size);
                body.AddThemeFontSizeOverride("bold_font_size", size + 5);
                if (body.GetContentHeight() <= box.Size.Y) break;
            }
            ui.QueueRedraw();
            button.QueueRedraw();
        }
        Arrange();
        var resize = Guarded(Arrange);
        ui.Resized += resize;
        undo.Remember(ui, () => ui.Resized -= resize);

        // Hide only the native artwork. The original nodes own the intro and text reveal.
        undo.Remember(banner, banner.Show);
        banner.Hide();
        if (won)
        {
            var tint = source.SelfModulate;
            undo.Remember(source, () => source.SelfModulate = tint);
            source.SelfModulate = Colors.Transparent;
        }
        Paint(ui, () => ResultPaint.Header(ui, title, zh, won));

        FitButton(button, hint);
        undo.Fade(image);
        undo.Fade(label);
        Paint(button, () => ResultPaint.Continue(button, label.Text, zh));

        // The game hides Continue synchronously before the score page reuses the same banner.
        void Changed()
        {
            if (!button.Visible) undo.Dispose();
        }
        button.VisibilityChanged += Changed;
        undo.Remember(button, () => button.VisibilityChanged -= Changed);
        screen.TreeExiting += undo.Dispose;
        undo.Remember(screen, () => screen.TreeExiting -= undo.Dispose);

        var tree = screen.GetTree();
        var intro = new Restore();
        undo.Remember(tree, intro.Dispose);
        void SyncIntro()
        {
            if (shade != null) shade.Modulate = ui.Modulate;
            body.Modulate = source.Modulate;
            if (won) body.VisibleRatio = source.VisibleRatio;
            if (body.Modulate.A >= 1 && (!won || body.VisibleRatio >= 1)) intro.Dispose();
        }
        var step = Guarded(SyncIntro);
        tree.ProcessFrame += step;
        intro.Remember(tree, () => tree.ProcessFrame -= step);
        GD.Print($"[Endfield-UI] Game over UI attached ({(won ? "victory" : "defeat")})");
    }

    private void FitButton(Control button, Control hint)
    {
        // Keep the top edge cached by the native entrance tween and the horizontal center.
        undo.Geometry(button);
        undo.Geometry(hint);
        var topCenter = button.Position + Vector2.Right * (button.Size.X / 2);
        button.Size = ResultPaint.ButtonSize;
        button.Position = topCenter - Vector2.Right * (button.Size.X / 2);
        button.PivotOffset = button.Size / 2;
        hint.Position = new(button.Size.X + 15, (button.Size.Y - hint.Size.Y) / 2);
    }

    private Control? Shade(ColorRect backstop)
    {
        // Keep the game's transition threshold and render the gradient behind all creatures.
        if (backstop.Material is not ShaderMaterial { ResourceLocalToScene: true } material) return null;
        var alpha = material.GetShaderParameter("alpha");
        if (alpha.VariantType != Variant.Type.Float) return null;
        var color = backstop.Color;
        undo.Remember(backstop, () => backstop.Color = color);
        undo.Remember(material, () => material.SetShaderParameter("alpha", alpha));
        material.SetShaderParameter("alpha", won ? .42f : .5f);
        backstop.Color = new Color("0b0c0d");
        var shade = Add(backstop, new TextureRect
        {
            Name = "SpireResultShade", Modulate = Colors.Transparent, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            Texture = new GradientTexture2D
            {
                Width = 4, Height = 256, FillTo = Vector2.Down,
                Gradient = new Gradient
                {
                    Offsets = [0, .35f, .66f, 1],
                    Colors = [new("090a0bce"), new("090a0b70"), new("090a0b10"), new("090a0bf2")]
                }
            }
        });
        shade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        return shade;
    }

    private T Add<T>(Control parent, T child) where T : Control
    {
        child.MouseFilter = Control.MouseFilterEnum.Ignore;
        parent.AddChild(child);
        undo.Remember(child, () => { child.Hide(); child.QueueFree(); });
        if (child.GetParent() != parent) throw new InvalidOperationException("Cannot attach result layer");
        return child;
    }

    private void Paint(Control node, Action draw)
    {
        var render = Guarded(draw);
        node.Draw += render;
        undo.Remember(node, () => { node.Draw -= render; node.QueueRedraw(); });
        node.QueueRedraw();
    }

    private Action Guarded(Action action) => () =>
    {
        try { action(); }
        catch (Exception error)
        {
            undo.Dispose();
            GD.PushWarning($"[Endfield-UI] Original game over screen restored: {error.GetType().Name}");
        }
    };
}
