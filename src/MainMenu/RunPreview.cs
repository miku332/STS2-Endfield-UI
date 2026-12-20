using Godot;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using static SpireSelect.UiTheme;

namespace SpireSelect.MainMenu;

// Use the same localized values and error state as the game's existing continue popup.
internal sealed class RunPreview
{
    private readonly NContinueRunInfo info;
    private readonly RichTextLabel date, progress, health, gold, ascension, error;
    private readonly TextureRect portrait;
    private readonly Control errorContainer;

    public RunPreview(NContinueRunInfo info)
    {
        this.info = info;
        T Get<T>(string name) where T : Node => info.GetNodeOrNull<T>("%" + name) ??
            throw new InvalidOperationException(name);
        date = Get<RichTextLabel>("DateLabel");
        progress = Get<RichTextLabel>("ProgressLabel");
        health = Get<RichTextLabel>("HealthLabel");
        gold = Get<RichTextLabel>("GoldLabel");
        ascension = Get<RichTextLabel>("AscensionLabel");
        errorContainer = Get<Control>("ErrorContainer");
        error = Get<RichTextLabel>("ErrorLabel");
        portrait = Get<TextureRect>("CharacterIcon");
    }

    public void Draw(Control canvas, Rect2 box, bool zh)
    {
        if (!info.HasResult) return;
        var theme = Shared;
        canvas.DrawSetTransform(box.Position);
        canvas.DrawRect(new(Vector2.Zero, box.Size), Bar);
        canvas.DrawRect(new(0, 0, 72, 5), Yellow);
        if (errorContainer.Visible)
        {
            canvas.DrawMultilineString(theme.Bold, new(26, 77), error.GetParsedText(),
                HorizontalAlignment.Left, 400, 22, 5, Paper);
        }
        else
        {
            canvas.Text(date.GetParsedText().Replace('\n', ' '), 26, 40, 406, 19, theme.Body, Paper);
            canvas.DrawLine(new(26, 69), new(432, 69), Muted);
            if (portrait.Texture is { } icon)
                canvas.DrawTextureRect(icon, new(26, 89, 58, 58), false);
            canvas.Text(progress.GetParsedText(), 100, 106, 330, 24, theme.Bold, Paper);
            if (ascension.Visible)
                canvas.Text(ascension.GetParsedText(), 100, 141, 330, 18, theme.Body, Paper);
            canvas.Text(zh ? "生命" : "HP", 26, 200, 56, 20, theme.Bold, Paper);
            canvas.Text(health.GetParsedText(), 88, 200, 138, 28, theme.Number, Paper);
            if (gold.Visible)
            {
                canvas.Text(zh ? "金币" : "Gold", 248, 200, 64, 20, theme.Bold, Paper);
                canvas.Text(gold.GetParsedText(), 318, 200, 113, 28, theme.Number, Paper);
            }
        }
        canvas.DrawSetTransform(Vector2.Zero);
    }
}
