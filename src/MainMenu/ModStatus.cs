using Godot;
using MegaCrit.Sts2.Core.Modding;
using static SpireSelect.UiTheme;

namespace SpireSelect.MainMenu;

// Keep the game's hover signals, localized rich text and error details intact.
internal sealed class ModStatus(Label warning, Control popup, RichTextLabel details)
{
    private readonly int count = ModManager.GetLoadedMods().Count();
    private readonly bool hasErrors = ModManager.Mods.Any(m => m.state == ModLoadState.Failed || m.errors?.Count > 0);
    public bool Expanded => popup.Visible;

    public void Activate(Restore restore)
    {
        restore.Geometry(warning);
        var clip = warning.ClipText;
        var color = warning.SelfModulate;
        restore.Remember(warning, () =>
        {
            warning.ClipText = clip;
            warning.SelfModulate = color;
        });
        warning.ClipText = true;
        warning.SelfModulate = Colors.Transparent;

        restore.Geometry(popup);
        restore.Fade(popup.GetNode<Control>("NinePatchRect"));
        popup.Draw += PaintBackground;
        restore.Remember(popup, () =>
        {
            popup.Draw -= PaintBackground;
            popup.QueueRedraw();
        });
        popup.QueueRedraw();
        var fit = details.FitContent;
        var scroll = details.ScrollActive;
        var spacing = details.HasThemeConstantOverride("line_separation") ? details.GetThemeConstant("line_separation") : (int?)null;
        var font = details.GetThemeFont("normal_font");
        var size = details.GetThemeFontSize("normal_font_size");
        restore.Remember(details, () =>
        {
            details.AddThemeFontOverride("normal_font", font);
            details.AddThemeFontSizeOverride("normal_font_size", size);
            details.FitContent = fit;
            details.ScrollActive = scroll;
            if (spacing.HasValue) details.AddThemeConstantOverride("line_separation", spacing.Value);
            else details.RemoveThemeConstantOverride("line_separation");
        });
        details.FitContent = false;
        details.ScrollActive = true;
        warning.GuiInput += ScrollDetails;
        restore.Remember(warning, () => warning.GuiInput -= ScrollDetails);
        details.AddThemeFontOverride("normal_font", Shared.Body);
        details.AddThemeConstantOverride("line_separation", 5);
    }

    public void Resize(MenuLayout layout)
    {
        // Both controls are anchored bottom-right.
        var status = layout.ModStatus;
        warning.Size = status.Size * layout.Scale;
        warning.Position = status.Position * layout.Scale;
        details.AddThemeFontSizeOverride("normal_font_size", Math.Max(13, Mathf.RoundToInt(17 * layout.Scale)));
        UpdatePopup(layout);
    }

    public void UpdatePopup(MenuLayout layout)
    {
        // The native MarginContainer adds 12 pixels on each side.
        var box = layout.ModDetails((details.GetContentHeight() + 24) / layout.Scale);
        var size = box.Size * layout.Scale;
        if (!popup.Size.IsEqualApprox(size)) popup.Size = size;
        var position = box.End * layout.Scale - popup.Size;
        if (!popup.Position.IsEqualApprox(position)) popup.Position = position;
    }

    // The game hides the popup when the mouse leaves the status label.
    private void ScrollDetails(InputEvent input)
    {
        if (!Expanded || input is not InputEventMouseButton { Pressed: true } wheel) return;
        if (wheel.ButtonIndex is not (MouseButton.WheelDown or MouseButton.WheelUp)) return;
        var bar = details.GetVScrollBar();
        if (!bar.Visible) return;
        bar.Value += (wheel.ButtonIndex == MouseButton.WheelDown ? 1 : -1) * bar.Page / 3;
        warning.AcceptEvent();
    }

    private void PaintBackground()
    {
        popup.DrawRect(new(Vector2.Zero, popup.Size), Bar);
        popup.DrawRect(new(0, 0, 64, 4), Yellow);
    }

    public void Draw(Control canvas, MenuLayout layout, bool zh)
    {
        var box = layout.ModStatus;
        float x = box.Position.X, y = box.GetCenter().Y;
        canvas.DrawLine(new(x - 16, y - 25), new(x - 16, y + 25), Muted);
        if (Expanded) canvas.DrawRect(box, KeyFill);
        var value = hasErrors ? "!" : count.ToString();
        canvas.DrawRect(new(x + 17, y - 19, 54, 38), hasErrors || Expanded ? Yellow : Paper);
        canvas.Text(value, x + 17, y, 54, 24, Shared.Number, Ink, HorizontalAlignment.Center);
        var title = hasErrors ? (zh ? $"已加载 {count} 个模组，检测到错误" : $"{count} loaded with errors")
            : zh ? "已加载模组" : count == 1 ? "Mod loaded" : "Mods loaded";
        // BaseLib appends its model hash on a separate line. Keep the value supplied by the game.
        var text = warning.Text;
        var split = text.IndexOf('\n');
        var info = split < 0 ? "" : text[(split + 1)..].ReplaceLineEndings(" / ").Trim();
        canvas.Text(title, x + 87, y - (info.Length > 0 ? 11 : 0), 174, 21, Shared.Bold, Paper);
        if (info.Length > 0) canvas.Text(info, x + 87, y + 15, 174, 14, Shared.Number, Rule);
    }
}
