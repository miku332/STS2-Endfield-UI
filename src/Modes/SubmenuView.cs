using Godot;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using MegaCrit.Sts2.Core.Nodes.Screens.ProfileScreen;
using static SpireSelect.UiTheme;

namespace SpireSelect.Modes;

// One instance per push. Child screens hide the parent without closing it.
internal abstract class SubmenuView : IDisposable
{
    protected readonly NSubmenu screen;
    protected readonly NBackButton back;
    protected Control canvas { get; private set; } = null!;
    protected readonly UiTheme theme = UiTheme.Shared;
    protected readonly Restore restore = new();
    protected readonly bool zh;
    protected ModeLayout layout;
    protected bool directional;
    private ButtonState backState;
    private readonly SceneTree tree;
    private readonly Control? loading;
    private readonly Label? loadingText;
    private Label? release;
    private Color releaseColor;
    private bool disposed;
    private Vector2 bounds;
    private int lastHash;

    protected SubmenuView(NSubmenu screen, bool zh)
    {
        this.screen = screen;
        this.zh = zh;
        tree = screen.GetTree();
        back = screen.GetNode<NBackButton>("BackButton");
        if (screen is NProfileScreen or NMultiplayerSubmenu or NMultiplayerHostSubmenu or NJoinFriendScreen)
        {
            loading = screen.GetNode<Control>("LoadingOverlay");
            loadingText = loading.GetNode<Label>("Label");
        }
    }

    protected abstract void Mount();
    protected virtual bool Prepare() => false;
    protected abstract int Count { get; }
    protected abstract void Refresh(Vector2 mouse, bool resized, ref HashCode hash);
    protected abstract void AlignContent();
    protected abstract void PaintContent();
    protected virtual bool FullPage => true;
    protected virtual Rect2 BackBox => layout.Back;
    protected virtual float TowerOpacity => .42f;

    public void Attach()
    {
        canvas = new Control { Name = "SpireModes", MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
        screen.AddChild(canvas);
        // Keep native loading, LAN dialogs and other overlays on top.
        screen.MoveChild(canvas, 0);
        canvas.Draw += Paint;
        screen.TreeExiting += Dispose;
        screen.SubmenuClosed += Dispose;
        screen.VisibilityChanged += SyncVisibility;
        if (FullPage)
        {
            restore.Geometry(back);
            restore.Fade(back);
        }
        if (loading != null && loadingText != null)
        {
            restore.Fade(loadingText);
            loading.Draw += PaintLoading;
            restore.Remember(loading, () =>
            {
                loading.Draw -= PaintLoading;
                loading.QueueRedraw();
            });
        }
        Mount();
        tree.ProcessFrame += Update;
        RenderingServer.FramePreDraw += Align;
        SyncVisibility();
        if (!disposed) GD.Print($"[Endfield-UI] {screen.Name} bound: {Count} entries");
    }

    private void SyncVisibility()
    {
        if (disposed) return;
        try
        {
            // ReleaseInfo sits above the entire submenu stack. Return it before a child view opens.
            if (!screen.IsVisibleInTree())
            {
                RestoreVersion();
                return;
            }
            if (release == null && NGame.Instance?.MainMenu?.GetNodeOrNull<Label>("ReleaseInfo") is { } label)
            {
                release = label;
                releaseColor = label.Modulate;
                label.Modulate = Colors.Transparent;
            }
            Update();
            canvas.QueueRedraw();
        }
        catch (Exception e) { Fail(e); }
    }

    private void RestoreVersion()
    {
        if (release != null && GodotObject.IsInstanceValid(release)) release.Modulate = releaseColor;
        release = null;
    }

    private void Update()
    {
        if (disposed || !screen.IsVisibleInTree()) return;
        try
        {
            if (screen.Size.X < 1 || screen.Size.Y < 1) return;
            bool resized = Prepare() || bounds != screen.Size || layout.Count != Count;
            if (resized)
            {
                bounds = screen.Size;
                layout = new ModeLayout(bounds.X, bounds.Y, Count);
                canvas.Size = new(layout.Page.Width, layout.Page.Height);
                canvas.Scale = Vector2.One * layout.Page.Scale;
                canvas.Visible = true;
                loading?.QueueRedraw();
            }
            if (loading?.Visible == true && ButtonPatch.Motion) loading.QueueRedraw();
            bool blocked = NModalContainer.Instance?.OpenModal != null;
            var mouse = blocked ? new Vector2(-1, -1) : canvas.GetLocalMousePosition();
            directional = !blocked && NControllerManager.Instance?.IsUsingDirectionalNavigation == true;
            var hash = new HashCode();
            hash.Add(bounds);
            if (FullPage)
            {
                bool hot = ModeLayout.Highlighted(BackBox, mouse, directional, back.HasFocus(), back.IsEnabled);
                backState = backState.Step(back.IsEnabled, hot, ButtonPatch.Pressed(back),
                    (float)screen.GetProcessDeltaTime(), ButtonPatch.Motion);
                hash.Add(backState);
                hash.Add(back.IsEnabled);
            }
            hash.Add(NControllerManager.Instance?.InputType);
            hash.Add(Count);
            Refresh(mouse, resized, ref hash);
            int key = hash.ToHashCode();
            if (resized || lastHash != key) canvas.QueueRedraw();
            lastHash = key;
            Align();
        }
        catch (Exception e) { Fail(e); }
    }

    protected void Align()
    {
        if (disposed || !canvas.Visible || !screen.IsVisibleInTree()) return;
        try
        {
            AlignContent();
            if (FullPage) Place(back, BackBox, Vector2.Zero);
        }
        catch (Exception e) { Fail(e); }
    }

    protected void Place(Control node, Rect2 area, Vector2 offset)
    {
        var box = layout.Page.ButtonBounds(area, offset);
        if (!node.Scale.IsEqualApprox(Vector2.One)) node.Scale = Vector2.One;
        if (!node.Size.IsEqualApprox(box.Size)) node.Size = box.Size;
        if (!node.Position.IsEqualApprox(box.Position)) node.Position = box.Position;
    }

    private void Paint()
    {
        if (disposed || !canvas.Visible) return;
        try
        {
            if (FullPage) Backdrop();
            PaintContent();
            if (FullPage) Footer();
        }
        catch (Exception e) { Fail(e); }
    }

    private void PaintLoading()
    {
        if (disposed || loading == null || loadingText == null || !canvas.Visible) return;
        try
        {
            var page = layout.Page;
            loading.DrawSetTransform(new Vector2(page.Width / 2, page.Height / 2) * page.Scale,
                0, Vector2.One * page.Scale);
            loading.DrawRect(new Rect2(-page.Width / 2, -page.Height / 2, page.Width, page.Height), new Color(Ink, .48f));
            loading.DrawRect(new(-264, -62, 528, 124), Bar);
            loading.DrawRect(new(-264, -62, 9, 124), Yellow);
            loading.Text(loadingText.Text, -220, -12, 440, 36, theme.Bold, Paper, HorizontalAlignment.Center);
            TransitionPaint.Ticks(loading, -68, 25, ButtonPatch.Motion ? Time.GetTicksMsec() % 10000 / 1000f : -1);
        }
        catch (Exception e) { Fail(e); }
    }

    protected virtual void Backdrop()
    {
        var page = layout.Page;
        canvas.DrawRect(layout.Background, Sheet);
        var scale = Math.Max(page.Width / 1920, page.Height / 1080);
        canvas.DrawSetTransformMatrix(new Transform2D(new(-scale, 0), new(0, scale),
            new(page.Width / 2 + 960 * scale, -146 * scale)));
        canvas.DrawTextureRect(theme.Tower, new(0, 0, 1920, 1280), false, new Color(Ink, TowerOpacity));
        canvas.DrawSetTransform(new(layout.Left, 0), 0, new(1, page.Height / 1080));
        var faint = new Color(Ink, .23f);
        foreach (int x in new[] { 844, 1162, 1590 })
            canvas.DrawDashedLine(new(x, 0), new(x, x == 844 ? 340 : 976), faint, 1, 3);
        canvas.DrawDashedLine(new(707, 206), new(1920 + layout.Left, 206), faint, 1, 3);
        canvas.DrawDashedLine(new(-layout.Left, 915), new(1920 + layout.Left, 915), faint, 1, 3);
        canvas.DrawLine(new(1240, 96), new(1644, 96), faint);
        canvas.DrawLine(new(1347, 0), new(1347, 341), faint);
        canvas.Route([new(757,394), new(757,292), new(844,205), new(844,139), new(947,36), new(947,0)], 1, [1,2,4]);
        canvas.Route([new(844,205), new(965,205), new(1074,96), new(1074,0)], .4f, [1,2]);
        canvas.Route([new(965,205), new(965,285), new(1061,381)], .4f, []);
        canvas.Flock([(1011,163,1,-15), (961,126,.55f,10), (1036,122,.5f,10), (1704,245,1.2f,8), (1770,224,.7f,-18)]);
    }

    private void Footer()
    {
        canvas.DrawSetTransform(Vector2.Zero);
        canvas.DrawRect(layout.Footer, Bar);
        if (back.IsEnabled)
        {
            var box = BackBox;
            canvas.DrawAction(box, ButtonRole.Back, backState, true, zh, true);
            canvas.KeyHint(back.GetNodeOrNull<Control>("%HotkeyIcon"), box.Position.X + 180, box.Position.Y + 14);
        }
        PaintFooterContent();
    }

    protected virtual void PaintFooterContent()
    {
        if (screen is NJoinFriendScreen) return;
        canvas.DrawSetTransform(new(layout.Left + 1838, layout.Page.BarTop + 52));
        var hint = (screen is NProfileScreen, directional) switch
        {
            (true, true) => zh ? "选择存档" : "Choose a profile",
            (true, false) => zh ? "点击选择存档" : "Click to select a profile",
            (false, true) => zh ? "选择模式" : "Choose a mode",
            _ => zh ? "点击选择模式" : "Click to select a mode"
        };
        if (!directional)
        {
            var x = -theme.Body.GetStringSize(hint, fontSize: 20).X - 38;
            canvas.DrawArc(new(x + 12, -5), 10, Mathf.Pi, Mathf.Tau, 18, Paper, 2, true);
            canvas.DrawArc(new(x + 12, 5), 10, 0, Mathf.Pi, 18, Paper, 2, true);
            canvas.DrawLine(new(x + 2, -5), new(x + 2, 5), Paper, 2);
            canvas.DrawLine(new(x + 22, -5), new(x + 22, 5), Paper, 2);
            canvas.DrawLine(new(x + 2, -2), new(x + 22, -2), Paper, 2);
            canvas.DrawColoredPolygon([new(x + 2,-2), new(x + 2,-6), new(x + 5,-12), new(x + 12,-15), new(x + 12,-2)], Paper);
        }
        canvas.Text(hint, -300, 0, 300, 20, theme.Body, Paper, HorizontalAlignment.Right);
    }

    protected void Fail(Exception error)
    {
        GD.PushWarning($"[Endfield-UI] Restoring {screen.GetType().Name}: {error.GetType().Name}");
        Dispose();
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        tree.ProcessFrame -= Update;
        RenderingServer.FramePreDraw -= Align;
        screen.VisibilityChanged -= SyncVisibility;
        screen.TreeExiting -= Dispose;
        screen.SubmenuClosed -= Dispose;
        RestoreVersion();
        restore.Dispose();
        if (GodotObject.IsInstanceValid(canvas))
        {
            canvas.Visible = false;
            canvas.QueueFree();
        }
    }
}
