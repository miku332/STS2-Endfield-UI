using Godot;
using MegaCrit.Sts2.Core.Events.Custom.CrystalSphereEvent;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Events;
using MegaCrit.Sts2.Core.Nodes.Events.Custom.CrystalSphere;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using static SpireSelect.Events.EventView;
using static SpireSelect.Events.CrystalSpherePaint;

namespace SpireSelect.Events;

internal sealed class CrystalSphereView(NCrystalSphereScreen screen, Restore undo, bool zh)
{
    private bool stopped;

    public void Attach(CrystalSphereMinigame game, NProceedButton proceed)
    {
        var ui = Need<Control>(screen, "Ui");
        var right = Need<VBoxContainer>(ui, "RightUi");
        var remaining = Need<RichTextLabel>(ui, "DivinationsLeft");
        var guide = Need<Control>(right, "Instructions");
        var title = new LocString("events", "CRYSTAL_SPHERE.title").GetFormattedText();
        int total = game.DivinationCount;
        undo.Geometry(right);
        Set(undo, right, "theme_override_constants/separation", Gap);
        Set(undo, Need<Control>(right, "Spacer"), "visible", false);
        undo.Fade(remaining);
        AttachTool(Need<NDivinationButton>(right, "BigDivinationButton"), "BIG DIVINATION");
        AttachTool(Need<NDivinationButton>(right, "SmallDivinationButton"), "SMALL DIVINATION");
        AttachGuide(guide);
        AttachProceed(proceed);

        void Arrange()
        {
            if (screen.Size.X <= 474 || screen.Size.Y <= 0) return;
            var area = Column(screen.Size);
            float scale = area.Size.X / Width;
            right.Size = area.Size / scale;
            right.Position = area.Position - ui.Position;
            right.Scale = Vector2.One * scale;
            ui.QueueRedraw();
        }
        Arrange();
        ui.Resized += Arrange;
        undo.Remember(ui, () => ui.Resized -= Arrange);
        Paint(ui, () => Backdrop(ui, screen.Size, title, zh));
        Paint(right, () =>
        {
            if (remaining.Visible) Count(right, game.DivinationCount, total, zh);
        });
        // The final reveal and the rewards finish asynchronously. Follow the game's visibility.
        game.DivinationCountChanged += right.QueueRedraw;
        remaining.VisibilityChanged += right.QueueRedraw;
        undo.Remember(remaining, () => remaining.VisibilityChanged -= right.QueueRedraw);
        undo.Remember(screen, () => game.DivinationCountChanged -= right.QueueRedraw);
    }

    private void AttachTool(NDivinationButton button, string caption)
    {
        var image = Need<TextureRect>(button, "ButtonImage");
        var outline = Need<TextureRect>(image, "Outline");
        var label = Need<Label>(button, "Label");
        var icon = Need<TextureRect>(button, "SizeIcon");
        var texture = icon.Texture ?? throw new InvalidOperationException("Missing divination icon");
        Set(undo, button, "custom_minimum_size", new Vector2(Width, ToolHeight));
        undo.Fade(image);
        undo.Fade(label);
        undo.Fade(icon);
        // SetActive toggles the outline for mouse, keyboard and controller alike.
        outline.VisibilityChanged += button.QueueRedraw;
        undo.Remember(outline, () => outline.VisibilityChanged -= button.QueueRedraw);
        Watch(button, hot => Tool(button, texture, label.Text, zh ? caption : "", outline.Visible, hot));
    }

    private void AttachGuide(Control guide)
    {
        var title = Need<RichTextLabel>(guide, "VBoxContainer/InstructionsTitle").GetParsedText();
        var text = new LocString("events", "CRYSTAL_SPHERE.minigame.instructions.description").GetRawText();
        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(text))
            throw new InvalidOperationException("Missing divination instructions");
        Set(undo, Need<Control>(guide, "NinePatchRect"), "visible", false);
        Set(undo, Need<Control>(guide, "VBoxContainer"), "visible", false);
        var body = new RichTextLabel
        {
            MouseFilter = Control.MouseFilterEnum.Ignore, BbcodeEnabled = true, ScrollActive = false,
            AutowrapMode = TextServer.AutowrapMode.WordSmart, Position = new(0, GuideTop + 54),
            Size = new(Width, 320), Text = Instructions(text)
        };
        undo.Remember(body, () => { body.Hide(); body.QueueFree(); });
        guide.AddChild(body);
        if (body.GetParent() != guide) throw new InvalidOperationException("Cannot attach divination instructions");
        body.AddThemeFontOverride("normal_font", UiTheme.Shared.Body);
        body.AddThemeFontOverride("bold_font", UiTheme.Shared.Bold);
        body.AddThemeColorOverride("default_color", new Color("e0e0e4"));
        body.AddThemeConstantOverride("line_separation", 3);
        for (int size = 22; size >= 16; size--)
        {
            body.AddThemeFontSizeOverride("normal_font_size", size);
            body.AddThemeFontSizeOverride("bold_font_size", size);
            if (body.GetContentHeight() <= body.Size.Y) break;
        }
        if (body.GetContentHeight() > body.Size.Y) throw new InvalidOperationException("Divination text too tall");
        Paint(guide, () => Guide(guide, title));
    }

    private void AttachProceed(NProceedButton button)
    {
        var label = Need<Label>(button, "Image/Label");
        var hint = Need<Control>(button, "HotkeyIcon");
        var votes = Need<Control>(button, "MultiplayerVoteContainer");
        Set(undo, Need<Control>(button, "Image"), "visible", false);
        undo.Geometry(button);
        undo.Geometry(hint);
        undo.Geometry(votes);
        Set(undo, button, "custom_minimum_size", ProceedSize);
        button.Size = ProceedSize;
        button.PivotOffset = ProceedSize / 2;
        hint.Position = new(-54, 16);
        votes.Position = new((ProceedSize.X - votes.Size.X) / 2, 82);
        Watch(button, hot => Proceed(button, label.Text, hot));
    }

    private void Watch(NButton button, Action<bool> draw)
    {
        void Refresh(NClickableControl _) => button.QueueRedraw();
        button.Focused += Refresh;
        button.Unfocused += Refresh;
        undo.Remember(button, () => { button.Focused -= Refresh; button.Unfocused -= Refresh; });
        Paint(button, () => draw(button.IsEnabled && ButtonPatch.Focused(button)));
    }

    private void Paint(Control node, Action draw)
    {
        void Render()
        {
            if (stopped) return;
            try { draw(); }
            catch (Exception error)
            {
                stopped = true;
                undo.Dispose();
                GD.PushWarning($"[Endfield-UI] Restoring crystal sphere: {error.GetType().Name}");
            }
        }
        node.Draw += Render;
        undo.Remember(node, () => { node.Draw -= Render; node.QueueRedraw(); });
        node.QueueRedraw();
    }
}
