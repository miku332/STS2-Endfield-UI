using Godot;
using static SpireSelect.UiTheme;

namespace SpireSelect.Modes;

internal sealed partial class ProfileView
{
    protected override void PaintContent()
    {
        canvas.DrawSetTransform(new(layout.Left, 0));
        canvas.MenuHeader(zh, "// MAIN MENU", "主菜单", "Main Menu", 294);
        canvas.Text((selected + 1).ToString("00"), 1660, 68, 112, 58, theme.Number, Ink, HorizontalAlignment.Right);
        canvas.Text("/", 1782, 80, 16, 28, theme.Number, Muted);
        canvas.Text(Count.ToString("00"), 1806, 82, 50, 24, theme.Number);
        canvas.DrawSetTransform(new(layout.Left, layout.Page.Top));
        if (zh)
        {
            canvas.DrawRect(new(153, 157, 45, 7), Ink);
            canvas.Text("PROFILE SELECT", 214, 160, 460, 21, theme.Label);
        }
        canvas.Text(zh ? "选择存档" : "PROFILE SELECT", 148, zh ? 225 : 209, 588, zh ? 82 : 64,
            zh ? theme.Bold : theme.Wordmark);
        for (int i = 0; i < Count; i++)
        {
            PaintCard(slots[i], i);
            if (slots[i].Delete.Visible) PaintDelete(slots[i]);
        }
    }

    private void PaintCard(Slot slot, int index)
    {
        var size = slot.Box.Size;
        float w = size.X;
        bool empty = !slot.Info.HasValue;
        var progress = Mathf.SmoothStep(0, 1, slot.Highlight.Sweep);
        var color = empty && progress < .5f ? Muted : Ink;
        canvas.DrawSetTransform(slot.Box.Position);
        canvas.Cut(new(Vector2.Zero, size), empty ? Recess : Raised, 24);
        canvas.DrawRect(new(0, 0, w, 4), empty ? Rule : Ink);
        float fill = progress * w;
        if (fill > w - 24) canvas.Cut(new(0, 0, fill, size.Y), PanelYellow, fill - w + 24);
        else if (fill > 0) canvas.DrawRect(new(0, 0, fill, size.Y), PanelYellow);
        if (fill > 0) canvas.DrawRect(new(0, size.Y - 7, progress * 94, 7), Ink);

        // The design grows upward. The icon and text stay aligned across all three slots.
        var origin = slot.Box.Position + new Vector2(0, size.Y - 436 + (slot.Highlight.Pressed ? 3 : 0));
        canvas.DrawSetTransform(origin);
        canvas.DrawTextureRect(slot.Icon.Texture, new(36, 41, 74, 74), false,
            new Color(Colors.White, empty ? .78f : 1));
        bool current = slot.Current.Visible;
        if (zh) canvas.Text($"PROFILE {index + 1:00}", 131, 54, 200, 14, theme.Label, Muted);
        canvas.Text(slot.Title.GetParsedText(), 131, zh ? 91 : 78, w - (current ? 308 : 168),
            zh ? 37 : 32, theme.Bold, color);
        if (current)
        {
            canvas.DrawRect(new(w - 158, 61, 122, 34), Ink);
            canvas.Check(new(w - 135, 78), Paper);
            canvas.Text(zh ? "当前存档" : "Current", w - 116, 78, 74, 17, theme.Bold, Paper);
        }
        canvas.DrawLine(new(36, 151), new(w - 36, 151), new Color(Ink, .29f));
        if (slot.Info is { } info)
        {
            canvas.Text(info.DurationLabel, 36, 197, w - 72, 20, theme.Body, Muted);
            canvas.Text(info.Duration, 36, 258, w - 72, 70, theme.Number);
            canvas.Text(info.UpdatedLabel, 36, 340, w - 72, 20, theme.Body, Muted);
            if (info.Clock.Length > 0)
            {
                canvas.Text(info.Date, 36, 380, 206, 30, theme.Number);
                canvas.DrawLine(new(249, 369), new(249, 391), new Color(Ink, .42f));
                canvas.Text(info.Clock, 269, 380, 180, 30, theme.Number);
            }
            else canvas.Text(info.Date, 36, 380, w - 72, 28, theme.Body);
        }
        else
        {
            float x = w / 2;
            canvas.DrawLine(new(x - 24, 260), new(x + 24, 260), color, 4);
            canvas.DrawLine(new(x, 236), new(x, 284), color, 4);
            canvas.Text(slot.Text, 36, 331, w - 72, 25, theme.Bold, color, HorizontalAlignment.Center);
            canvas.DrawSetTransform(slot.Box.Position);
            for (int i = 0; i < 16; i++)
            {
                float end = w - 15 - i * 10;
                canvas.DrawLine(new(end - 12, size.Y - 1), new(end, size.Y - 14), new Color(Ink, .2f), 3, true);
            }
        }
    }

    private void PaintDelete(Slot slot)
    {
        var origin = slot.DeleteBox.Position;
        float y = slot.Danger.Pressed ? 30 : 27;
        float progress = slot.Danger.Sweep;
        var color = progress > .5f ? Colors.White : Ink;
        canvas.DrawSetTransform(origin);
        canvas.Cut(new(Vector2.Zero, slot.DeleteBox.Size), Chip.Lerp(DeleteRed, progress), 10);
        canvas.Text(slot.DeleteTitle.Text, 66, y, 96, 20, theme.Body, color);
        canvas.DrawSetTransform(origin + new Vector2(27, y - 13), 0, Vector2.One * .5f);
        canvas.TrashIcon(color);
    }
}
