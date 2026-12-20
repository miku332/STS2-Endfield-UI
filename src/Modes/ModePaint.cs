using Godot;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using static SpireSelect.UiTheme;

namespace SpireSelect.Modes;

internal sealed partial class ModeView
{
    protected override void PaintContent()
    {
        Heading();
        for (int i = 0; i < cards.Length; i++) PaintCard(cards[i], i == focus);
    }

    private void Heading()
    {
        canvas.DrawSetTransform(new(layout.Left, 0));
        canvas.MenuHeader(zh, "// MODE SELECT", "模式选择", "Choose a mode", zh ? 320 : 390);
        if (focus >= 0)
        {
            canvas.Text((focus + 1).ToString("00"), 1660, 68, 112, 58, theme.Number, Ink, HorizontalAlignment.Right);
            canvas.Text("/", 1782, 80, 16, 28, theme.Number, Muted);
            canvas.Text(cards.Length.ToString("00"), 1806, 82, 50, 24, theme.Number);
        }
        canvas.DrawSetTransform(new(layout.Left, layout.Page.Top));
        var (name, english) = screen switch
        {
            NMultiplayerSubmenu => ("多人模式", "MULTIPLAYER"),
            NMultiplayerHostSubmenu => ("创建游戏", "HOST GAME"),
            _ => ("单人模式", "SINGLEPLAYER")
        };
        if (zh)
        {
            canvas.DrawRect(new(87, 163, 45, 7), Ink);
            canvas.Text(english, 148, 166, 420, 23, theme.Label);
        }
        canvas.Text(zh ? name : english, 82, zh ? 235 : 214, 632, zh ? 98 : 76,
            zh ? theme.Bold : theme.Wordmark);
    }

    private void PaintCard(Card card, bool active)
    {
        var box = card.Box;
        float w = box.Size.X, h = box.Size.Y;
        bool enabled = card.Button.IsEnabled;
        var color = enabled ? Ink : Muted;
        canvas.DrawSetTransform(box.Position);
        if (card.Mode is Mode.Lobby or Mode.LanHost)
        {
            PaintNetwork(card.Mode, box.Size, active);
            return;
        }
        canvas.Cut(new(Vector2.Zero, box.Size), enabled ? Raised : Chip, 24);
        float progress = active ? Mathf.SmoothStep(0, 1, highlight) : 0;
        if (progress * w > 1)
        {
            var sweep = progress * w;
            canvas.Cut(new(0, 0, sweep, h), PanelYellow, Math.Min(24, sweep / 2));
        }
        if (home)
        {
            PaintHome(card, progress, color);
            return;
        }
        var texture = card.Portrait.Texture!;
        var image = ModeLayout.Artwork(w, progress, texture.GetSize());
        canvas.DrawTextureRect(texture, image, false, enabled ? Colors.White : card.Portrait.SelfModulate);
        if (!enabled && card.Lock.Texture is { } padlock) canvas.DrawTextureRect(padlock, image, false);
        float y = image.End.Y;
        if (zh) canvas.Text(card.Mode.ToString().ToUpperInvariant(), 24, y + 35, w - 104, 14, theme.Label, color);
        canvas.Text(card.Title.Text, 24, y + (zh ? 66 : 56), w - 104, 36, theme.Bold, color);
        canvas.DrawLine(new(24, y + 111), new(w - 24, y + 111), new Color(Ink, .34f));
        var text = card.Description.GetParsedText().Replace("\r", "").Replace("\n\n", "\n").Trim();
        canvas.Paragraph(text, ModeLayout.Description(box, y, progress), 19, active ? Ink : Muted);
        if (active && progress > .8f)
        {
            canvas.DrawRect(new(0, h - 8, 74, 8), Ink);
            canvas.DrawLine(new(w - 79, h - 36), new(w - 31, h - 36), Ink, 4);
            canvas.DrawPolyline([new(w - 47, h - 52), new(w - 31, h - 36), new(w - 47, h - 20)], Ink, 4, true);
        }
        canvas.DrawSetTransform(box.Position + new Vector2(w - 68, y + 36));
        Icon(card.Mode, color);
    }

    private void Icon(Mode mode, Color color)
    {
        void Stroke(params Vector2[] path) => canvas.DrawPolyline(path, color, 2.5f, true);
        switch (mode)
        {
            case Mode.Standard:
                Stroke(new(2,41), new(42,41));
                Stroke(new(5,41), new(5,32), new(11,27), new(11,36));
                Stroke(new(39,41), new(39,32), new(33,27), new(33,36));
                Stroke(new(15,41), new(15,19), new(22,5), new(29,19), new(29,41));
                Stroke(new(15,19), new(29,19));
                Stroke(new(22,24), new(22,32));
                Stroke(new(22,5), new(22,0));
                break;
            case Mode.Daily:
                canvas.DrawRect(new(4,9,36,30), color, false, 2.5f);
                Stroke(new(4,18), new(40,18));
                Stroke(new(13,3), new(13,14));
                Stroke(new(31,3), new(31,14));
                for (int i = 0; i < 5; i++) canvas.DrawRect(new(11 + i % 3 * 9, 24 + i / 3 * 7, 5, 2.5f), color);
                break;
            case Mode.Blitz:
                Stroke(new(24,3), new(36,3), new(26,18), new(38,18), new(14,41), new(19,25), new(8,25), new(24,3));
                Stroke(new(3,11), new(13,11));
                Stroke(new(1,17), new(9,17));
                Stroke(new(4,33), new(11,33));
                break;
            case Mode.Dread:
                canvas.DreadMark(Vector2.Zero, color);
                break;
            case Mode.Custom:
                foreach (var (x, y) in new[] { (10,9), (26,22), (14,35) })
                {
                    Stroke(new(2,y), new(x,y));
                    Stroke(new(x+8,y), new(42,y));
                    canvas.DrawRect(new(x,y-4,8,8), color, false, 2.5f);
                }
                break;
        }
    }
}
