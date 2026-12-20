using Godot;
using static SpireSelect.UiTheme;

namespace SpireSelect.Modes;

internal sealed partial class CompendiumView
{
    protected override void PaintContent()
    {
        canvas.DrawSetTransform(new(layout.Left + 14, 0));
        canvas.MenuHeader(zh, "// MAIN MENU", "主菜单", "Main Menu", 294);
        canvas.Text((selected + 1).ToString("00"), 1624, 68, 112, 58, theme.Number, Ink, HorizontalAlignment.Right);
        canvas.Text("/", 1746, 80, 16, 28, theme.Number, Muted);
        canvas.Text(cards.ToString("00"), 1770, 82, 42, 24, theme.Number);
        canvas.DrawSetTransform(new(layout.Left, layout.Page.Top));
        if (zh)
        {
            canvas.DrawRect(new(157, 165, 38, 6), Ink);
            canvas.Text("COMPENDIUM", 211, 168, 420, 19, theme.Label);
        }
        canvas.Text(zh ? "百科大全" : "COMPENDIUM", 153, zh ? 230 : 211, 560, zh ? 78 : 64,
            zh ? theme.Bold : theme.Wordmark);
        for (int i = 0; i < cards; i++) PaintCard(entries[i]);
    }

    private void PaintSurface(Entry entry, Color fill, float cut)
    {
        var size = entry.Box.Size;
        canvas.DrawSetTransform(entry.Box.Position);
        canvas.Cut(new(Vector2.Zero, size), fill, cut);
        float width = size.X * Mathf.SmoothStep(0, 1, entry.State.Sweep);
        if (width > 0)
        {
            float edge = width - (size.X - cut);
            if (edge > 0) canvas.Cut(new(0, 0, width, size.Y), PanelYellow, edge);
            else canvas.DrawRect(new(0, 0, width, size.Y), PanelYellow);
        }
        if (entry.State.Pressed) canvas.DrawSetTransform(entry.Box.Position + new Vector2(0, 3));
    }

    private void PaintCard(Entry entry)
    {
        bool enabled = entry.Button.IsEnabled;
        var color = enabled ? Ink : Muted;
        PaintSurface(entry, enabled ? Raised : Chip, 24);
        var box = entry.Box;
        float progress = Mathf.SmoothStep(0, 1, entry.State.Sweep);
        var texture = entry.Art.Texture!;
        var art = ModeLayout.Artwork(box.Size.X, progress, texture.GetSize());
        canvas.DrawTextureRect(texture, art, false, enabled ? Colors.White : entry.Art.SelfModulate);
        float y = art.End.Y;
        if (zh) canvas.Text(entry.Caption, 24, y + 33, 284, 14, theme.Label, color);
        canvas.Text(entry.Title.Text, 24, y + (zh ? 64 : 50), 279, 34, theme.Bold, color);
        canvas.DrawLine(new(24, y + 99), new(356, y + 99), new Color(Ink, .34f));
        var desc = CompendiumLayout.Description(box, y);
        canvas.Paragraph(entry.Description!.GetParsedText().Trim(), desc, 17, progress > .5f ? Ink : Muted);

        float mid = y + 51;
        if (progress > .5f)
        {
            canvas.DrawLine(new(310, mid), new(353, mid), Ink, 3);
            canvas.DrawPolyline([new(338, mid - 15), new(353, mid), new(338, mid + 15)], Ink, 3, true);
            canvas.DrawRect(new(0, box.Size.Y - 6 - (entry.State.Pressed ? 3 : 0), 68, 6), Ink);
        }
        else if (enabled)
        {
            canvas.DrawLine(new(329, mid + 10), new(349, mid - 10), Ink, 3, true);
            canvas.DrawPolyline([new(331, mid - 10), new(349, mid - 10), new(349, mid + 8)], Ink, 3);
        }
    }

    protected override void PaintFooterContent()
    {
        for (int i = cards; i < entries.Length; i++)
        {
            var e = entries[i];
            PaintSurface(e, KeyFill, 10);
            var color = !e.Button.IsEnabled ? Muted : e.State.Sweep >= .5f ? Ink : Paper;
            var texture = e.Art.Texture!;
            var size = texture.GetSize();
            size *= Math.Min(54 / size.X, 42 / size.Y);
            canvas.DrawTextureRect(texture, new Rect2(new Vector2(51, 36) - size / 2, size), false);
            if (zh) canvas.Text(e.Caption, 96, 21, 160, 12, theme.Label, color);
            canvas.Text(e.Title.Text, 96, zh ? 46 : 36, 160, 24, theme.Bold, color);
        }
    }
}
