using Godot;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Runs;

namespace SpireSelect.Maps;

internal sealed class MapView(NMapScreen screen, RunState run, bool zh) : IDisposable
{
    private readonly Restore undo = new();
    private readonly List<(NButton Button, TextureRect? Tool)> buttons = new();
    private readonly HashSet<NButton> active = new();
    private readonly List<CanvasItem> faded = new(), hiddenTextures = new();
    private Control canvas = null!, backdrop = null!, paper = null!;
    private Control legend = null!, heading = null!, hint = null!, tools = null!;
    private NMapShareButton share = null!;
    private VBoxContainer items = null!;
    private MapLayout layout;
    private string act = "", title = "", english = "";
    private bool stopped, refreshPending;

    private static T Need<T>(Node root, string path) where T : Node =>
        root.GetNodeOrNull<T>(path) ?? throw new InvalidOperationException($"Missing {root.Name}/{path}");

    private static bool Live(Node node) => GodotObject.IsInstanceValid(node) && !node.IsQueuedForDeletion();

    public bool Matches(RunState state, bool chinese) => !stopped && run == state && zh == chinese &&
        Live(canvas) && Live(backdrop) && backdrop.GetParent() == canvas && Live(paper) && paper.GetParent() == canvas &&
        (screen.GetNodeOrNull<Control>("TheMap") is not { } map || map == canvas) &&
        Live(heading) && Live(legend) && heading.GetParent() == legend && legend.GetParent() == screen &&
        Live(items) && Live(hint) && Live(tools) && Live(share) && buttons.All(b => Live(b.Button)) &&
        faded.All(Live) && hiddenTextures.All(Live);

    public void Attach()
    {
        canvas = Need<Control>(screen, "TheMap");
        backdrop = Need<NMapBg>(canvas, "MapBg");
        var points = Need<Control>(canvas, "Points");
        var paths = Need<Control>(canvas, "Paths");
        if (backdrop.GetIndex() >= paths.GetIndex() || paths.GetIndex() >= points.GetIndex())
            throw new InvalidOperationException("Unexpected map layers");

        // Place the grid behind the native parchment without moving its drawing or input layers.
        paper = Layer(canvas, "SpireMapPaper");
        canvas.MoveChild(paper, backdrop.GetIndex());
        Paint(paper, () => MapPaint.PaperLayer(paper, act, title, english, layout.Scale));
        StyleLegend();
        StyleTools();
        Layout();
        screen.VisibilityChanged += OnVisibility;
        undo.Remember(screen, () => screen.VisibilityChanged -= OnVisibility);
        var resize = Guarded(() => Layout());
        var track = Guarded(FollowCanvas);
        var step = Guarded(Step);
        screen.Resized += resize;
        undo.Remember(screen, () => screen.Resized -= resize);
        canvas.ItemRectChanged += track;
        canvas.TreeEntered += track;
        undo.Remember(canvas, () => { canvas.ItemRectChanged -= track; canvas.TreeEntered -= track; });
        var tree = screen.GetTree();
        tree.ProcessFrame += step;
        undo.Remember(tree, () => tree.ProcessFrame -= step);
        screen.TreeExiting += Exit;
        undo.Remember(screen, () => screen.TreeExiting -= Exit);
    }

    // Redraw existing layers when returning from an overlay. Keep the native legend
    // visibility, entrance tween and the share viewport's temporary parenting.
    private void OnVisibility()
    {
        // The scene tree can still be locked during VisibilityChanged.
        refreshPending = screen.IsVisibleInTree();
    }

    public void Refresh()
    {
        refreshPending = false;
        UpdateAct();
        paper.Show();
        heading.Show();
        if (backdrop.GetParent() == canvas && paper.GetIndex() + 1 != backdrop.GetIndex())
        {
            int index = backdrop.GetIndex() - (paper.GetIndex() < backdrop.GetIndex() ? 1 : 0);
            canvas.MoveChild(paper, index);
        }
        foreach (var node in faded) node.Modulate = Colors.Transparent;
        foreach (var node in hiddenTextures) node.SelfModulate = Colors.Transparent;
        Layout(keepSlide: true);
        heading.QueueRedraw();
        foreach (var (button, _) in buttons) button.QueueRedraw();
    }

    public void UpdateAct()
    {
        var model = run.Act;
        act = $"ACT {run.CurrentActIndex + 1:00}";
        title = model.Title.GetFormattedText();
        english = zh && model.Id.Entry is ("OVERGROWTH" or "UNDERDOCKS" or "HIVE" or "GLORY" or "FACTORY")
            ? model.Id.Entry : "";
        paper.QueueRedraw();
    }

    private Control Layer(Control parent, string name)
    {
        var layer = new Control { Name = name, MouseFilter = Control.MouseFilterEnum.Ignore };
        undo.Remember(layer, () => { layer.Hide(); layer.QueueFree(); });
        parent.AddChild(layer);
        if (layer.GetParent() != parent) throw new InvalidOperationException($"Cannot attach {name}");
        return layer;
    }

    private void StyleLegend()
    {
        legend = Need<TextureRect>(screen, "MapLegend");
        hint = Need<Control>(legend, "LegendHotkeyIcon");
        var caption = Need<Label>(legend, "Header");
        items = Need<VBoxContainer>(legend, "LegendItems");
        var rows = items.GetChildren().OfType<NMapLegendItem>().ToArray();
        if (rows.Length != 6 || items.GetChildCount() != rows.Length)
            throw new InvalidOperationException("Unexpected legend rows");

        HideTexture(legend);
        Fade(caption);
        undo.Geometry(legend);
        undo.Geometry(items);
        undo.Geometry(hint);
        heading = Layer(legend, "SpireHeading");
        heading.Size = new(244, 58);
        Paint(heading, () => MapPaint.Legend(heading, caption.Text, zh));
        foreach (var row in rows)
        {
            var label = Need<Label>(row, "MegaLabel");
            var icon = Need<TextureRect>(row, "Icon");
            Fade(label);
            Minimum(row, new(244, 71));
            undo.Geometry(icon);
            icon.Size = new(57, 57);
            icon.PivotOffset = icon.Size / 2;
            // Icon is center-anchored to the native row, which the VBox will resize.
            icon.Position = row.Size / 2 + new Vector2(-122, -28.5f);
            Watch(row);
            Paint(row, () => MapPaint.Row(row, label.Text, active.Contains(row)));
        }
        items.Size = new(244, 426);
    }

    private void StyleTools()
    {
        tools = Need<NinePatchRect>(screen, "DrawingTools");
        var box = Need<HBoxContainer>(tools, "HBoxContainer");
        var toolHint = Need<Control>(tools, "DrawingToolsHotkey");
        HideTexture(tools);
        undo.Geometry(tools);
        undo.Geometry(box);
        undo.Geometry(toolHint);
        int gap = box.GetThemeConstant("separation");
        undo.Remember(box, () => box.AddThemeConstantOverride("separation", gap));
        box.AddThemeConstantOverride("separation", 8);
        foreach (string name in new[] { "DrawButton", "EraseButton", "ClearButton" })
        {
            var button = Need<NButton>(box, name);
            var icon = Need<TextureRect>(button, "Icon");
            var image = icon.Texture ?? throw new InvalidOperationException(name);
            Minimum(button, new(76, 60));
            Fade(icon);
            Watch(button, icon);
            Paint(button, () => MapPaint.Action(button, image, null, active.Contains(button)));
        }
        tools.Size = new(244, 68);
        toolHint.Position = new(-56, 10);
        box.Size = new(244, 60);
        box.Position = new(0, 4);
        share = Need<NMapShareButton>(screen, "ShareButton");
        var content = Need<Control>(share, "LabelContainer");
        var text = Need<Label>(content, "HBoxContainer/Label");
        var glyph = Need<TextureRect>(content, "HBoxContainer/Icon");
        var texture = glyph.Texture ?? throw new InvalidOperationException("Missing share icon");
        undo.Geometry(share);
        Fade(text);
        Fade(glyph);
        var background = Need<TextureRect>(share, "ButtonImage");
        HideTexture(background);
        Fade(Need<TextureRect>(background, "Shadow"));
        Watch(share);
        Paint(share, () => MapPaint.Action(share, texture, text.Text, active.Contains(share)));
    }

    private void Layout(bool keepSlide = false)
    {
        if (screen.Size.X <= 0 || screen.Size.Y <= 0) return;
        layout = MapLayout.Fit(screen.Size.X, screen.Size.Y);
        legend.Scale = tools.Scale = Vector2.One * layout.Scale;
        legend.Position = new(keepSlide ? legend.Position.X : screen.Size.X * .8f, layout.LegendY);
        float left = layout.LegendInset / layout.Scale;
        heading.Position = new(left, 0);
        items.Position = new(left, 58);
        hint.Position = new(left - 54, -4);
        tools.Position = layout.Tools;
        share.Position = layout.Share;
        FollowCanvas();
        paper.QueueRedraw();
    }

    private void FollowCanvas()
    {
        // The share button temporarily reparents TheMap to a tall SubViewport.
        bool sharing = canvas.GetParent() != screen;
        var bounds = MapLayout.PaperBounds(canvas.Position, screen.Size, sharing, backdrop.GetRect());
        if (paper.Position != bounds.Position) paper.Position = bounds.Position;
        if (paper.Size != bounds.Size) paper.Size = bounds.Size;
    }

    private void Watch(NButton button, TextureRect? tool = null) => buttons.Add((button, tool));

    private void UpdateVisibleMap()
    {
        FollowCanvas();
        foreach (var (button, tool) in buttons)
        {
            bool on = ButtonPatch.Focused(button) || tool?.SelfModulate.A > .8f;
            if (on ? active.Add(button) : active.Remove(button)) button.QueueRedraw();
        }
    }

    private void Step()
    {
        if (stopped || !screen.IsVisibleInTree()) return;
        if (refreshPending) MapPatch.Bind(screen, run, true);
        if (!stopped) UpdateVisibleMap();
    }

    private void Fade(CanvasItem node)
    {
        faded.Add(node);
        undo.Fade(node);
    }

    private void HideTexture(CanvasItem node)
    {
        hiddenTextures.Add(node);
        var old = node.SelfModulate;
        undo.Remember(node, () => node.SelfModulate = old);
        node.SelfModulate = Colors.Transparent;
    }

    private void Minimum(Control node, Vector2 size)
    {
        var old = node.CustomMinimumSize;
        undo.Remember(node, () => node.CustomMinimumSize = old);
        node.CustomMinimumSize = size;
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
        if (stopped) return;
        try { action(); }
        catch (Exception error) { MapPatch.Release(screen, error); }
    };

    private void Exit() => MapPatch.Release(screen);

    public void Dispose()
    {
        stopped = true;
        undo.Dispose();
    }
}
