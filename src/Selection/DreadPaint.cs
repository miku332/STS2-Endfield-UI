using Godot;
using static SpireSelect.UiTheme;

namespace SpireSelect.Selection;

internal sealed partial class SelectionView
{
    private void UpdateDread(Choice choice, Vector2 origin, float scale, ref HashCode hash)
    {
        var d = dread!;
        d.Read(choice.Button);
        var box = surface.Rotation;
        Place(d.Tick, box.Position.X, box.Position.Y, box.Size.X, box.Size.Y);
        var chain = SelectionSurface.Chain(d.Chain.GetChildCount(), d.Chain.IsBreaking);
        d.Chain.Scale = Vector2.One * (chain.Scale * zoom);
        Place(d.Chain, chain.Center, ContentTop + 657);
        hash.Add(d.Character.Id);
        hash.Add(d.Streak);
        hash.Add(d.RecordLabels);
        hash.Add(d.RecordValues);
        hash.Add(d.Tick.Visible);
        hash.Add(d.Tick.IsEnabled);
        hash.Add(d.Tick.IsTicked);
        hash.Add(Over(d.Tick));
        if (motion && d.Tick.Visible && d.Tick.IsTicked) hash.Add(d.RotationIcon.Rotation);
        hash.Add(d.RotationButton.Visible);
        hash.Add(d.Continuing);
        // The subviewport extends past both vertical edges for the original shake.
        var frame = d.Viewport.GetParent<Control>();
        Vector2 size = d.Viewport.Size;
        if (size.X < 1 || frame.Size.X < 1 || frame.Size.Y < 1) return;
        var ratio = size / frame.Size;
        if (!sideParty) origin.Y = surface.FooterTop - 895;
        var center = (origin * zoom - frame.Position) * ratio;
        portrait.Update(animation, d.Character.Id.Entry, center, scale * zoom * ratio.X);
    }

    private void PaintDread(DreadPanel d)
    {
        var shift = 18 * MathF.Pow(1 - fade, 3);
        overlay.DrawSetTransform(new(-shift, ContentTop));
        overlay.DrawRect(new(86, 176, 34, 6), Ink);
        string name = d.Character.ShortTitle.GetFormattedText();
        var english = "THE " + d.Character.Id.Entry.Replace('_', ' ');
        overlay.Text(zh ? english : "// CHARACTER", 134, 179, 496, 25, theme.Label);
        overlay.Text(name, 81, 265, 553, 110, theme.Bold);
        if (d.Continuing)
        {
            if (d.RotationIcon.Texture is { } arrow) overlay.DrawTextureRect(arrow, new(86, 386, 36, 36), false, Ink);
            overlay.Text(d.NextCaption(), 137, 404, 491, 24, theme.Bold);
        }
        else overlay.Paragraph(d.Description, new(86, 360, 550, 109), 22);
        Line(86, 486, 636);
        overlay.Text("// WIN STREAK", 86, 541, 171, 13, theme.Label, Muted);
        overlay.Text(d.Rotating ? (zh ? "轮换连胜" : "Rotating streak") : (zh ? "当前连胜" : "Win streak"),
            86, 571, 173, 24, theme.Bold);
        overlay.Text(d.Streak.ToString(), 260, 558, 67, 72, theme.Number, Ink, HorizontalAlignment.Right);
        if (d.RecordValues.Length > 0)
        {
            overlay.DrawLine(new(361, 518), new(361, 599), Rule);
            var titles = d.RecordLabels.Split('\n');
            var scores = d.RecordValues.Split('\n');
            overlay.Text("// PERSONAL BEST", 396, 541, 175, 13, theme.Label, Muted);
            overlay.Text(titles[0], 396, 571, 165, 24, theme.Bold);
            overlay.Text(scores[0], 562, 558, 72, 72, theme.Number, Ink, HorizontalAlignment.Right);
            if (scores.Length > 1 && titles.Length > 1)
            {
                overlay.Text(titles[1], 86, 616, 451, 17, theme.Body, Muted);
                overlay.Text(scores[1], 545, 616, 88, 21, theme.Number, Muted, HorizontalAlignment.Right);
            }
        }
        overlay.DrawSetTransform(Vector2.Zero);
        if (!d.Tick.Visible) return;
        var box = surface.Rotation;
        float y = box.GetCenter().Y;
        bool hot = d.Tick.IsEnabled && Over(d.Tick);
        overlay.Cut(box, hot || d.Tick.IsTicked ? Yellow : Chip, 13);
        var color = d.Tick.IsEnabled ? Ink : Muted;
        overlay.CheckBoxFrame(new(111, y - 13, 26, 26), color, d.Tick.IsTicked, 3);
        if (d.Tick.IsTicked) overlay.Check(new(124, y), Yellow);
        overlay.Text(d.TickCaption, 157, y, 395, 24, theme.Bold, color);
        if (d.RotationIcon.Texture is { } icon)
        {
            overlay.DrawSetTransform(new(591, y), motion ? d.RotationIcon.Rotation : 0);
            overlay.DrawTextureRect(icon, new(-21, -21, 42, 42), false, color);
            overlay.DrawSetTransform(Vector2.Zero);
        }
    }
}
