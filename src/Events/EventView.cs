using Godot;
using MegaCrit.Sts2.Core.Nodes.Events;
using static SpireSelect.UiTheme;
using static SpireSelect.Events.EventLayout;

namespace SpireSelect.Events;

internal sealed class EventView(NEventLayout screen, string subtitle) : IDisposable
{
    private readonly Restore undo = new(), page = new();
    private readonly List<EventChoice> choices = new();
    private TextureRect portrait = null!;
    private VBoxContainer column = null!, options = null!;
    private RichTextLabel description = null!;
    private Control paper = null!, heading = null!;
    private Vector2 viewport, minimum;
    private float seam;
    private bool stopped;

    internal static T Need<T>(Node parent, string name) where T : Node =>
        parent.GetNodeOrNull<T>(name) ?? throw new InvalidOperationException($"Missing {parent.Name}/{name}");

    internal static void Set(Restore restore, Control node, string key, Variant value)
    {
        var previous = node.Get(key);
        restore.Remember(node, () => node.Set(key, previous));
        node.Set(key, value);
    }

    internal static void StyleText(Restore restore, RichTextLabel label, Color color)
    {
        Set(restore, label, "theme_override_fonts/normal_font", Shared.Body);
        Set(restore, label, "theme_override_fonts/bold_font", Shared.Bold);
        Set(restore, label, "theme_override_colors/font_shadow_color", Colors.Transparent);
        Set(restore, label, "theme_override_colors/default_color", color);
    }

    public void Attach()
    {
        portrait = Need<TextureRect>(screen, "Portrait");
        column = Need<VBoxContainer>(screen, "VBoxContainer");
        options = Need<VBoxContainer>(column, "OptionsContainer");
        description = Need<RichTextLabel>(column, "EventDescription");
        var title = Need<Label>(column, "Title");
        var shared = Need<Label>(column, "SharedEventLabel");
        var spacer = Need<Control>(column, "Spacer");
        if (portrait.Texture == null || portrait.Size.X <= 0 || portrait.Size.Y <= 0 ||
            portrait.GetIndex() >= column.GetIndex()) throw new InvalidOperationException("Unexpected event artwork");

        undo.Geometry(portrait);
        undo.Geometry(column);
        portrait.PivotOffset = column.PivotOffset = Vector2.Zero;
        paper = Layer(screen, "SpireEventPaper");
        screen.MoveChild(paper, portrait.GetIndex() + 1);
        Paint(undo, screen, () => screen.DrawRect(new Rect2(-screen.Position, viewport).Grow(120), Bar));
        Paint(undo, paper, () => EventPaint.PaperLayer(paper, seam));

        Set(undo, column, "theme_override_constants/separation", 8);
        Set(undo, options, "theme_override_constants/separation", (int)Gap);
        Set(undo, spacer, "custom_minimum_size", new Vector2(0, 28));
        Set(undo, title, "custom_minimum_size", new Vector2(0, 164));
        Set(undo, title, "self_modulate", Colors.Transparent);
        heading = Layer(title, "SpireEventTitle");
        heading.Size = new(Width, 164);
        Paint(undo, heading, () => EventPaint.Heading(heading, subtitle, title.Text));
        Set(undo, shared, "theme_override_colors/font_color", new Color("205d89"));
        Set(undo, shared, "theme_override_colors/font_shadow_color", Colors.Transparent);
        StyleText(undo, description, Ink);
        Set(undo, description, "horizontal_alignment", (int)HorizontalAlignment.Left);
        Set(undo, description, "theme_override_constants/line_separation", 3);
        Set(undo, description, "theme_override_font_sizes/normal_font_size", 27);
        Set(undo, description, "theme_override_font_sizes/bold_font_size", 27);
        Arrange();
        var tree = screen.GetTree();
        tree.ProcessFrame += Step;
        undo.Remember(tree, () => tree.ProcessFrame -= Step);
        screen.TreeExiting += Exit;
        undo.Remember(screen, () => screen.TreeExiting -= Exit);
    }

    private Control Layer(Control parent, string name)
    {
        var layer = new Control { Name = name, MouseFilter = Control.MouseFilterEnum.Ignore };
        undo.Remember(layer, () => { layer.Hide(); layer.QueueFree(); });
        parent.AddChild(layer);
        if (layer.GetParent() != parent) throw new InvalidOperationException($"Cannot attach {name}");
        return layer;
    }

    private void Paint(Restore restore, Control canvas, Action draw)
    {
        void Render()
        {
            if (stopped) return;
            try { draw(); }
            catch (Exception error) { EventPatch.Release(screen, error); }
        }
        canvas.Draw += Render;
        restore.Remember(canvas, () => { canvas.Draw -= Render; canvas.QueueRedraw(); });
        canvas.QueueRedraw();
    }

    public void RefreshPage()
    {
        page.Dispose();
        choices.Clear();
        string original = description.Text, readable = EventText.OnLight(original);
        if (original != readable)
        {
            page.Remember(description, () => { if (description.Text == readable) description.Text = original; });
            description.Text = readable;
        }
        heading.QueueRedraw();
        foreach (var node in options.GetChildren())
        {
            if (node is not NEventOptionButton button) throw new InvalidOperationException("Unknown event choice");
            var choice = new EventChoice(button);
            choice.Attach(page, choices.Count);
            Paint(page, button, choice.Draw);
            choices.Add(choice);
        }
        Arrange();
    }

    private void Step()
    {
        if (stopped || !screen.IsInsideTree()) return;
        try
        {
            if (screen.Size != viewport || column.GetCombinedMinimumSize() != minimum) Arrange();
            foreach (var choice in choices) choice.Update();
        }
        catch (Exception error) { EventPatch.Release(screen, error); }
    }

    private void Arrange()
    {
        // FitContent can change after Godot wraps the new page. Let both long and
        // short pages settle at their own minimum height, independent of the last page.
        viewport = screen.Size;
        if (viewport.X <= 0 || viewport.Y <= 0) return;
        minimum = column.GetCombinedMinimumSize();
        column.Size = new(Math.Max(Width, minimum.X), minimum.Y);
        var layout = Fit(viewport, portrait.Size, column.Size);
        seam = layout.Seam;
        var offset = -screen.Position; // Keep the room's shake transform on all layers.
        portrait.Scale = Vector2.One * layout.ArtScale;
        portrait.Position = offset + layout.ArtOrigin;
        column.Scale = Vector2.One * layout.Scale;
        column.Position = offset + layout.Column.Round();
        paper.Position = offset;
        paper.Size = viewport;
        paper.QueueRedraw();
        screen.QueueRedraw();
    }

    private void Exit() => EventPatch.Release(screen);

    public void Dispose()
    {
        stopped = true;
        page.Dispose();
        undo.Dispose();
    }
}
