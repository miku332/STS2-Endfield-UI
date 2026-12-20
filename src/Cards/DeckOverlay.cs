using Godot;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using static SpireSelect.UiTheme;

namespace SpireSelect.Cards;

internal abstract class DeckOverlay(Control screen, bool zh) : IDisposable
{
    protected readonly Control root = screen;
    protected readonly bool chinese = zh;
    protected readonly Restore undo = new();
    protected readonly Control canvas = new() { Name = "SpireCardBrowser", MouseFilter = Control.MouseFilterEnum.Ignore };
    protected DeckLayout layout;
    protected NTickbox? upgrade;
    protected bool disposed;
    private Vector2 size;
    private int count = -1, lastHash;
    protected abstract int Count { get; }
    protected abstract void Align(bool resized, ref HashCode hash);
    protected abstract void Draw();
    protected virtual bool ShowUpgrade => upgrade is { Visible: true };
    protected const HorizontalAlignment Center = HorizontalAlignment.Center, Right = HorizontalAlignment.Right;
    private readonly SceneTree tree = screen.GetTree();

    protected void Attach()
    {
        root.AddChild(canvas);
        canvas.Draw += Paint;
        root.TreeExiting += Dispose;
        tree.ProcessFrame += Update;
        RenderingServer.FramePreDraw += Update;
        Update();
    }

    protected void Frost(Control node, float light) => Backdrop.Frost(node, light, undo);

    protected void Prepare(Control button)
    {
        undo.Geometry(button);
        button.PivotOffset = Vector2.Zero;
        // NTickbox restores its own modulation on enable, including when the inspector opens.
        if (button is NTickbox)
        {
            foreach (var child in button.GetChildren().OfType<CanvasItem>()) undo.Fade(child);
        }
        else undo.Fade(button);
    }

    protected void Fit(Control button, Rect2 area)
    {
        var local = button.GetParent<Control>().GetGlobalTransform().AffineInverse() * canvas.GetGlobalTransform();
        var scale = local.Scale * area.Size / button.Size.Max(Vector2.One);
        var pos = local * area.Position;
        if (!button.Scale.IsEqualApprox(scale)) button.Scale = scale;
        if (!button.Position.IsEqualApprox(pos)) button.Position = pos;
    }

    protected void Ignore(Control part)
    {
        var filter = part.MouseFilter;
        undo.Remember(part, () => part.MouseFilter = filter);
        part.MouseFilter = Control.MouseFilterEnum.Ignore;
    }

    protected void PrepareGrid(NCardGrid grid, Control content, NScrollbar scroll)
    {
        undo.Fade(grid.GetNode<Control>("BorderGradient"));
        Prepare(scroll);
        undo.Geometry(grid);
        undo.Geometry(content);
        // A viewport resize must not temporarily change the column count of recycled rows.
        float right = content.AnchorRight, bottom = content.AnchorBottom;
        undo.Remember(content, () => { content.AnchorRight = right; content.AnchorBottom = bottom; });
        content.AnchorRight = content.AnchorBottom = 0;
        int offset = grid.YOffset;
        bool clip = grid.ClipContents;
        undo.Remember(grid, () => { grid.YOffset = offset; grid.ClipContents = clip; });
        grid.ClipContents = true;
        grid.YOffset = DeckLayout.Inset - 80;
    }

    protected void AlignGrid(NCardGrid grid, Control content, NScrollbar scroll, ref HashCode hash)
    {
        var area = layout.Grid;
        var origin = area.Position * layout.Page.Scale;
        var scale = Vector2.One * (layout.Page.Scale * layout.Zoom);
        if (!grid.Size.IsEqualApprox(area.Size)) grid.Size = area.Size;
        if (!grid.Position.IsEqualApprox(origin)) grid.Position = origin;
        if (!grid.Scale.IsEqualApprox(scale)) grid.Scale = scale;
        // InitGrid defers a size with 320 spare units. Trim that tail, including after sorting.
        var size = new Vector2(layout.ContentWidth, layout.ContentHeight);
        if (!content.Size.IsEqualApprox(size)) content.Size = size;
        var pos = new Vector2((area.Size.X - size.X) / 2, layout.Scroll(content.Position.Y));
        if (!Mathf.IsEqualApprox(pos.Y, content.Position.Y)) grid.SetScrollPosition(pos.Y);
        if (!content.Position.IsEqualApprox(pos)) content.Position = pos;
        bool show = layout.Travel > 0;
        if (scroll.Visible != show) scroll.Visible = show;
        var filter = show ? Control.MouseFilterEnum.Stop : Control.MouseFilterEnum.Ignore;
        if (scroll.MouseFilter != filter) scroll.MouseFilter = filter;
        Fit(scroll, layout.Track);
        hash.Add(pos.Y);
    }

    protected void DrawScroll(Control content)
    {
        var thumb = layout.Thumb(content.Position.Y);
        if (!thumb.HasArea()) return;
        canvas.DrawRect(new(thumb.Position.X, layout.Track.Position.Y, 4, layout.Track.Size.Y), new Color(Colors.White, .23f));
        canvas.DrawRect(thumb, Paper);
    }

    protected void ComparisonArrow(Vector2 center)
    {
        Chevron(center - new Vector2(23, 0), new Color(Paper, .42f));
        Chevron(center - new Vector2(1, 0), Paper);
    }

    private void Chevron(Vector2 p, Color color)
    {
        canvas.DrawColoredPolygon([p + new Vector2(0,-18), p + new Vector2(10,-18), p + new Vector2(24,0),
            p + new Vector2(10,18), p + new Vector2(0,18), p + new Vector2(14,0)], color);
    }

    protected bool Hot(Rect2 box) => box.HasPoint(canvas.GetLocalMousePosition());
    protected void Update()
    {
        if (disposed || !root.IsVisibleInTree() || root.Size.X < 1 || root.Size.Y < 1) return;
        try
        {
            bool resized = root.Size != size || Count != count;
            if (resized)
            {
                size = root.Size;
                count = Count;
                layout = new(size.X, size.Y, count);
                canvas.Size = new(layout.Page.Width, layout.Page.Height);
                canvas.Scale = Vector2.One * layout.Page.Scale;
            }
            var hash = new HashCode();
            if (upgrade != null)
            {
                Fit(upgrade, layout.Upgrade);
                hash.Add(upgrade.GetNodeOrNull<Control>("HotkeyIcon")?.Visible);
                hash.Add(ShowUpgrade);
                hash.Add(upgrade.IsTicked);
                hash.Add(Hot(layout.Upgrade));
                hash.Add(upgrade.HasFocus());
            }
            Align(resized, ref hash);
            int key = hash.ToHashCode();
            if (resized || key != lastHash) canvas.QueueRedraw();
            lastHash = key;
        }
        catch (Exception error) { Fail(error); }
    }

    private void Paint()
    {
        if (disposed || count < 0) return;
        try
        {
            canvas.DrawRect(new(0, layout.Footer, layout.Page.Width, 100), Bar);
            canvas.DrawLine(new(0, layout.Footer), new(layout.Page.Width, layout.Footer), Muted);
            if (upgrade != null && ShowUpgrade)
            {
                var box = layout.Upgrade;
                var point = new Vector2(box.End.X - (chinese ? 128 : 196), box.GetCenter().Y);
                var check = new Rect2(point - new Vector2(13,13), new(26,26));
                bool focus = Hot(box) || upgrade.HasFocus();
                canvas.CheckBoxFrame(check, upgrade.IsTicked || focus ? Yellow : Paper, upgrade.IsTicked);
                if (upgrade.IsTicked) canvas.Check(point, Ink);
                canvas.Text(chinese ? "查看升级" : "View Upgrades", point.X + 27, point.Y, box.End.X - point.X - 27, 24, Shared.Bold, Paper, Right);
                canvas.KeyHint(upgrade.GetNodeOrNull<Control>("HotkeyIcon"), box.Position.X - 52, point.Y - 21);
            }
            Draw();
        }
        catch (Exception error) { Fail(error); }
    }

    public void Fail(Exception error)
    {
        GD.PushWarning($"[Endfield-UI] Restoring {root.GetType().Name}: {error.GetType().Name}");
        Dispose();
    }

    public virtual void Dispose()
    {
        if (disposed) return;
        disposed = true;
        tree.ProcessFrame -= Update;
        RenderingServer.FramePreDraw -= Update;
        root.TreeExiting -= Dispose;
        canvas.Draw -= Paint;
        undo.Dispose();
        canvas.Hide();
        canvas.QueueFree();
    }
}
