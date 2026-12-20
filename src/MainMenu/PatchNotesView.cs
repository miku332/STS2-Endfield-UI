using Godot;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;

namespace SpireSelect.MainMenu;

internal sealed partial class PatchNotesView(NPatchNotesScreen screen, NScrollableContainer scroll,
    DateTime date, bool zh, Action close) : IDisposable
{
    private readonly Restore restore = new();
    private readonly SceneTree tree = screen.GetTree();
    private readonly NButton back = screen.GetNode<NBackButton>("BackButton");
    private readonly NButton previous = screen.GetNode<NGoldArrowButton>("PrevButton");
    private readonly NButton next = screen.GetNode<NGoldArrowButton>("NextButton");
    private readonly NButton toggle = screen.GetNode<NPatchNotesButton>("PatchNotesToggle");
    private readonly MarginContainer original = scroll.GetNode<MarginContainer>("Content");
    private readonly RichTextLabel source = scroll.GetNode<RichTextLabel>("Content/PatchText");
    private Control canvas = null!;
    private VBoxContainer column = null!;
    private PatchNotesLayout layout;
    private Vector2 size;
    private ButtonState backState, prevState, nextState;
    private bool disposed, moving;
    private int last;
    public bool HasPrevious => previous.Visible;

    public void Attach()
    {
        if (string.IsNullOrWhiteSpace(source.Text) || scroll.Scrollbar == null || scroll.GetParent() != screen)
            throw new InvalidOperationException("Missing patch notes content");
        canvas = new Control { Name = "SpirePatchNotes", MouseFilter = Control.MouseFilterEnum.Stop };
        screen.AddChild(canvas);
        screen.MoveChild(canvas, 0);
        restore.Remember(canvas, () => { canvas.Hide(); canvas.QueueFree(); });
        canvas.Draw += Paint;
        foreach (var button in new[] { back, previous, next })
        {
            restore.Geometry(button);
            restore.Fade(button);
            var minimum = button.CustomMinimumSize;
            restore.Remember(button, () => button.CustomMinimumSize = minimum);
            button.CustomMinimumSize = Vector2.Zero;
            button.PivotOffset = Vector2.Zero;
        }
        // Keep the native confirm shortcut but avoid an invisible mouse target in the upper corner.
        restore.Fade(toggle);
        var behavior = toggle.MouseBehaviorRecursive;
        restore.Remember(toggle, () => toggle.MouseBehaviorRecursive = behavior);
        toggle.MouseBehaviorRecursive = Control.MouseBehaviorRecursiveEnum.Disabled;
        if (screen.GetParent().GetNodeOrNull<Label>("ReleaseInfo") is { } release) restore.Fade(release);

        var bar = scroll.Scrollbar;
        restore.Fade(bar);
        restore.Geometry(bar);
        restore.Geometry(scroll);
        var clip = scroll.ClipChildren;
        bool clipping = scroll.ClipContents;
        restore.Remember(scroll, () => { scroll.ClipChildren = clip; scroll.ClipContents = clipping; });
        scroll.ClipChildren = CanvasItem.ClipChildrenMode.Disabled;
        scroll.ClipContents = true;
        column = new VBoxContainer { Name = "SpireText", MouseFilter = Control.MouseFilterEnum.Ignore,
            Size = new(PatchNotesLayout.TextWidth, 0) };
        scroll.AddChild(column);
        restore.Remember(column, () => { column.Hide(); column.QueueFree(); });
        PatchNotesText.Populate(column, source.Text);
        bool visible = original.Visible;
        restore.Remember(original, () => original.Visible = visible);
        original.Hide();
        restore.Remember(scroll, () =>
        {
            if (!scroll.IsInsideTree() || scroll.IsQueuedForDeletion()) return;
            scroll.SetContent(original);
            scroll.InstantlyScrollToTop();
        });
        scroll.SetContent(column);
        Resize();
        scroll.InstantlyScrollToTop();
        column.ItemRectChanged += Moved;
        screen.VisibilityChanged += CheckClosed;
        screen.TreeExiting += close;
        tree.ProcessFrame += Update;
        RenderingServer.FramePreDraw += Align;
    }

    private void CheckClosed()
    {
        if (!screen.Visible) close();
    }

    private static void Place(Control target, Rect2 rect, float scale = 1)
    {
        var factor = Vector2.One * scale;
        if (!target.Scale.IsEqualApprox(factor)) target.Scale = factor;
        if (!target.Size.IsEqualApprox(rect.Size)) target.Size = rect.Size;
        if (!target.Position.IsEqualApprox(rect.Position)) target.Position = rect.Position;
    }

    private void Resize()
    {
        size = screen.Size;
        if (size.X <= 0 || size.Y <= 0) throw new InvalidOperationException("Invalid patch notes viewport");
        layout = new(size.X, size.Y);
        var page = layout.Page;
        Place(canvas, new(0, 0, page.Width, page.Height), page.Scale);
        Place(scroll, layout.Target(layout.Reading), page.Scale);
        Place(scroll.Scrollbar, new(layout.Track.Position - layout.Reading.Position, layout.Track.Size));
        Place(previous, layout.Target(layout.Previous), page.Scale);
        Place(next, layout.Target(layout.Next), page.Scale);
        Place(back, layout.Target(layout.Back), page.Scale);
        Measure();
        canvas.QueueRedraw();
    }

    private void Measure()
    {
        column.Size = new(PatchNotesLayout.TextWidth, column.GetCombinedMinimumSize().Y);
        scroll.UpdatePadding();
        if (!scroll.Scrollbar.Visible) scroll.InstantlyScrollToTop();
        Moved();
    }

    // Drag and controller input are processed by the original NScrollableContainer.
    private void Moved()
    {
        if (moving || disposed) return;
        moving = true;
        try
        {
            var y = layout.ScrollY(column.Position.Y, column.Size.Y);
            if (y != column.Position.Y) column.Position = new(0, y);
            canvas.QueueRedraw();
        }
        catch (Exception e) { Fail(e); }
        finally { moving = false; }
    }

    private void Align()
    {
        if (disposed || !screen.IsVisibleInTree()) return;
        // The back button animates its own scale and position after ProcessFrame.
        try { Place(back, layout.Target(layout.Back), layout.Page.Scale); }
        catch (Exception e) { Fail(e); }
    }

    private void Update()
    {
        if (disposed || !screen.IsVisibleInTree()) return;
        try
        {
            if (!size.IsEqualApprox(screen.Size)) Resize();
            if (!Mathf.IsEqualApprox(column.GetCombinedMinimumSize().Y, column.Size.Y)) Measure();
            float dt = (float)screen.GetProcessDeltaTime();
            ButtonState Step(NButton button, ButtonState state) => !button.Visible ? default :
                state.Step(button.IsEnabled, ButtonPatch.Focused(button), ButtonPatch.Pressed(button), dt, ButtonPatch.Motion);
            backState = Step(back, backState);
            prevState = Step(previous, prevState);
            nextState = Step(next, nextState);
            int key = HashCode.Combine(backState, prevState, nextState, previous.Visible, next.Visible,
                scroll.Scrollbar.Visible, scroll.Scrollbar.Value, back.IsEnabled);
            if (key != last) canvas.QueueRedraw();
            last = key;
        }
        catch (Exception e) { Fail(e); }
    }

    private void Fail(Exception e)
    {
        close();
        GD.PushWarning($"[Endfield-UI] Patch notes restored: {e.GetType().Name}");
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        tree.ProcessFrame -= Update;
        RenderingServer.FramePreDraw -= Align;
        screen.VisibilityChanged -= CheckClosed;
        screen.TreeExiting -= close;
        if (GodotObject.IsInstanceValid(column)) column.ItemRectChanged -= Moved;
        if (GodotObject.IsInstanceValid(scroll) && scroll.IsQueuedForDeletion()) scroll.Hide();
        restore.Dispose();
    }
}
