using Godot;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using static SpireSelect.UiTheme;

namespace SpireSelect;

internal sealed class DialogView : IDisposable
{
    public const string CanvasName = "SpireDialog";

    private readonly Control popup;
    private readonly NModalContainer host;
    private readonly NVerticalPopup panel;
    private readonly NPopupYesNoButton cancel, confirm;
    private readonly Label header, noText, yesText;
    private readonly RichTextLabel description;
    private readonly SceneTree tree;
    private readonly Restore restore = new();
    private readonly UiTheme theme = Shared;
    private readonly bool zh, paired;
    private readonly DialogKind kind;
    private DialogLayout layout;
    private ProfileDeletion? deletion;
    private IntroNotice? intro;
    private MapScreenshotNotice? screenshot;
    private Vector2 viewport, parentSize;
    private string text = "", source = "";
    private int fontSize;
    private const TextServer.LineBreakFlag Breaks = TextServer.LineBreakFlag.Mandatory |
        TextServer.LineBreakFlag.WordBound | TextServer.LineBreakFlag.Adaptive;
    private readonly Control canvas;
    private bool disposed, cancelHot, confirmHot;
    private int lastHash;

    public DialogView(Control popup, NModalContainer host, bool zh, DialogKind kind)
    {
        this.popup = popup;
        this.host = host;
        this.zh = zh;
        this.kind = kind;
        tree = popup.GetTree();
        panel = popup.GetNode<NVerticalPopup>("VerticalPopup");
        cancel = panel.GetNode<NPopupYesNoButton>("NoButton");
        confirm = panel.GetNode<NPopupYesNoButton>("YesButton");
        header = panel.GetNode<Label>("Header");
        description = panel.GetNode<RichTextLabel>("Description");
        noText = cancel.GetNode<Label>("Visuals/Label");
        yesText = confirm.GetNode<Label>("Visuals/Label");
        paired = cancel.Visible;
        if (panel.GetChildCount() != 4 || (!paired && kind is not (DialogKind.Error or DialogKind.Timeout)) || !confirm.Visible ||
            cancel.IsYes || !confirm.IsYes || popup.ClipContents || !panel.PivotOffset.IsZeroApprox())
            throw new InvalidOperationException("Unknown confirmation controls");
        canvas = new Control
        {
            Name = CanvasName, MouseFilter = Control.MouseFilterEnum.Ignore
        };
    }

    public void Attach()
    {
        popup.AddChild(canvas);
        popup.TreeExiting += Dispose;
        canvas.Draw += Paint;
        // Restore parent size first so the bottom-anchored buttons do not shift on fallback.
        restore.Geometry(cancel);
        restore.Geometry(confirm);
        restore.Geometry(panel);
        // Modulate hides the old skin without changing focus, signal bindings or hotkeys.
        restore.Fade(panel);
        if (popup is NSettingsScreenPopup)
        {
            // Reset tutorials has a second frame texture on the root.
            var original = popup.SelfModulate;
            restore.Remember(popup, () => popup.SelfModulate = original);
            popup.SelfModulate = Colors.Transparent;
        }
        var filter = description.MouseFilter;
        restore.Remember(description, () => description.MouseFilter = filter);
        description.MouseFilter = Control.MouseFilterEnum.Ignore;
        tree.ProcessFrame += Update;
        Update();
        if (!disposed) GD.Print($"[Endfield-UI] {kind} dialog bound");
    }

    private void Reflow(Vector2 size)
    {
        viewport = size;
        parentSize = popup.Size;
        source = description.Text;
        text = description.GetParsedText().Trim();
        if (string.IsNullOrWhiteSpace(header.Text) || text.Length == 0 || text.Length > 4096 ||
            source.Contains("[url", StringComparison.OrdinalIgnoreCase) ||
            source.Contains("[img", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Unsupported dialog content");

        if (kind == DialogKind.DeleteProfile)
        {
            deletion = ProfileDeletion.Parse(header.Text, source, zh);
            layout = ProfileDeletion.Layout(viewport, zh);
        }
        else if (kind is DialogKind.FirstRun or DialogKind.Tutorial)
        {
            intro = IntroNotice.Parse(kind, text, zh);
            layout = IntroNotice.Layout(viewport, zh);
        }
        else if (kind == DialogKind.MapSaved)
        {
            screenshot = MapScreenshotNotice.Parse(source);
            layout = screenshot.Measure(viewport, zh);
        }
        else layout = MeasureDialog();
        panel.Size = canvas.Size = layout.Size;
        if (paired) Place(cancel, layout.Cancel);
        Place(confirm, layout.Confirm);
        panel.Scale = canvas.Scale = Vector2.One * layout.Scale;
        canvas.QueueRedraw();
    }

    private DialogLayout MeasureDialog()
    {
        // Measure with the same font, wrap flags and width used for drawing.
        // Preserve paragraph breaks, room for shortcuts, and the complete error message.
        float width = DialogLayout.InitialWidth(kind);
        fontSize = 28;
        Vector2 Measure() => theme.Body.GetMultilineStringSize(text, HorizontalAlignment.Center,
            width - 64, fontSize, -1, Breaks);
        if (Measure().Y > 150) width = 864;
        var measured = Measure();
        while (fontSize > 20 && (measured.Y > 580 || measured.X > width - 63))
        {
            fontSize--;
            measured = Measure();
        }
        if (measured.Y > 580 || measured.X > width - 63)
            throw new InvalidOperationException("Dialog text exceeds layout capacity");
        return new DialogLayout(viewport, paired, width, measured.Y);
    }

    private static void Place(Control button, Rect2 area)
    {
        button.Scale = Vector2.One;
        button.Size = area.Size;
        button.Position = area.Position;
        if (!button.Size.IsEqualApprox(area.Size)) throw new InvalidOperationException("Unexpected popup button size");
    }

    private void Align()
    {
        // The full-screen abandon root slides from +100 to 0. Use its resting
        // transform so the native tween still carries both the skin and buttons.
        Control anchor = popup is NAbandonRunConfirmPopup ? host : popup;
        var origin = layout.OriginIn(anchor.GetGlobalTransformWithCanvas());
        if (!panel.Position.IsEqualApprox(origin)) panel.Position = origin;
        if (!canvas.Position.IsEqualApprox(origin)) canvas.Position = origin;
    }

    private void Update()
    {
        if (disposed) return;
        try
        {
            if (!ReferenceEquals(host.OpenModal, popup) || cancel.Visible != paired || !confirm.Visible || panel.GetChildCount() != 4)
            {
                Dispose();
                return;
            }
            var size = popup.GetViewportRect().Size;
            if (size.X < 1 || size.Y < 1) return;
            if (viewport != size || parentSize != popup.Size || source != description.Text ||
                (deletion != null && deletion.Title != header.Text)) Reflow(size);
            Align();

            var mouse = canvas.GetLocalMousePosition();
            var controller = NControllerManager.Instance;
            bool directional = controller?.IsUsingDirectionalNavigation == true;
            cancelHot = layout.Highlight(false, mouse, directional, cancel.HasFocus(), cancel.IsEnabled);
            confirmHot = layout.Highlight(true, mouse, directional, confirm.HasFocus(), confirm.IsEnabled);
            var key = HashCode.Combine(cancelHot, confirmHot, cancel.IsEnabled, confirm.IsEnabled,
                controller?.InputType, directional, header.Text, HashCode.Combine(noText.Text, yesText.Text,
                    ButtonPatch.Pressed(cancel), ButtonPatch.Pressed(confirm)));
            if (key != lastHash) canvas.QueueRedraw();
            lastHash = key;
        }
        catch (Exception error) { Fail(error); }
    }

    private void Paint()
    {
        if (disposed) return;
        try
        {
            float width = layout.Size.X;
            canvas.DrawRect(new(0, 0, width, layout.BarTop), Sheet);
            canvas.DrawRect(new(0, 0, width, 6), Ink);
            canvas.Cut(new(0, layout.BarTop, width, 118), Bar, 20);
            bool timeout = kind == DialogKind.Timeout;
            if (timeout)
                NetworkPaint.TimeoutCaption(canvas, width, zh);
            else if (zh)
            {
                var label = kind switch
                {
                    DialogKind.FirstRun => "MULTIPLAYER",
                    DialogKind.Tutorial => "TUTORIALS",
                    DialogKind.MapSaved => "MAP SCREENSHOT",
                    DialogKind.Quit => "QUIT GAME",
                    DialogKind.DeleteProfile => "DELETE PROFILE",
                    DialogKind.Abandon => "ABANDON RUN",
                    DialogKind.Disconnect => "DISCONNECT",
                    DialogKind.Reset => "RESET",
                    DialogKind.Load => "LOAD GAME",
                    DialogKind.Mods => "LOAD MODS",
                    _ => "ERROR"
                };
                var caption = "// " + label;
                float side = (width - theme.Label.GetStringSize(caption, fontSize: 15).X) / 2 - 22;
                canvas.DrawLine(new(32, 56), new(side, 56), Rule);
                canvas.DrawLine(new(width - side, 56), new(width - 32, 56), Rule);
                canvas.Text(caption, 32, 56, width - 64, 15, theme.Label, Ink, HorizontalAlignment.Center);
            }
            canvas.Text(header.Text, 32, timeout ? 120 : zh ? 104 : 90, width - 64, 52, theme.Bold, Ink, HorizontalAlignment.Center);
            var area = layout.Body;
            float y = area.GetCenter().Y + (timeout ? 10 : zh ? 0 : -16);
            if (intro != null) intro.Paint(canvas, layout, zh);
            else if (screenshot != null) screenshot.Paint(canvas, layout, zh);
            else if (deletion != null) deletion.Paint(canvas, layout);
            else if (area.Size.Y <= 40 && !text.Contains('\n'))
                canvas.Text(text, 32, y, area.Size.X, fontSize, theme.Body, Ink, HorizontalAlignment.Center);
            else
                canvas.DrawMultilineString(theme.Body, new(32, area.Position.Y + theme.Body.GetAscent(fontSize) - (zh || timeout ? 0 : 16)),
                    text, HorizontalAlignment.Center, area.Size.X, fontSize, -1, Ink, Breaks);
            if (paired) Choice(cancel, noText.Text, layout.Cancel, cancelHot);
            Choice(confirm, yesText.Text, layout.Confirm, confirmHot);
        }
        catch (Exception error) { Fail(error); }
    }

    private void Choice(NPopupYesNoButton button, string label, Rect2 area, bool hot)
    {
        // Never suggest a destructive action by highlighting it while idle.
        var icon = DialogRules.Icon(kind, button.IsYes);
        bool delete = icon == DialogIcon.Trash;
        bool active = button.IsEnabled && DialogLayout.Accent(kind, button.IsYes, paired, hot, cancelHot);
        var color = active && !delete ? Ink : button.IsEnabled ? Paper : Rule;
        canvas.DrawSetTransform(area.Position);
        canvas.Cut(new(Vector2.Zero, area.Size), !active ? KeyFill : delete ? DeleteRed : Yellow, 13);
        bool pressed = hot && ButtonPatch.Pressed(button);
        canvas.DrawFeedback(area.Size, button.IsEnabled, pressed);
        if (pressed) canvas.DrawSetTransform(area.Position + new Vector2(0, 3));
        var hint = button.GetNodeOrNull<Control>("HotkeyIcon");
        bool showHint = hint?.IsVisibleInTree() == true;
        if (icon == DialogIcon.None)
        {
            var box = DialogLayout.PlainLabel(area.Size, showHint);
            canvas.Text(label, box.Position.X, box.GetCenter().Y, box.Size.X, 27, theme.Bold, color, HorizontalAlignment.Center);
            canvas.KeyHint(hint, area.Size.X - 70, 16);
            return;
        }
        float available = area.Size.X - (showHint ? 152 : 94);
        float width = Math.Min(available, theme.Bold.GetStringSize(label, fontSize: 27).X);
        float x = (area.Size.X - width - 46) / 2;
        if (showHint) x -= 22;
        if (delete)
        {
            var origin = area.Position + new Vector2(0, pressed ? 3 : 0);
            canvas.DrawSetTransform(origin + new Vector2(x + 1, 24), 0, Vector2.One * .5f);
            canvas.TrashIcon(color);
            canvas.DrawSetTransform(origin);
        }
        else if (icon == DialogIcon.Folder)
        {
            canvas.DrawPolyline([new(x + 2, 46), new(x + 2, 28), new(x + 11, 28), new(x + 14, 32),
                new(x + 25, 32), new(x + 25, 36)], color, 2.2f, true);
            canvas.DrawPolyline([new(x + 2, 46), new(x + 6, 36), new(x + 27, 36), new(x + 23, 46),
                new(x + 2, 46)], color, 2.2f, true);
        }
        else if (icon == DialogIcon.Check)
            canvas.DrawPolyline([new(x + 2, 37), new(x + 11, 46), new(x + 26, 28)], color, 3.2f, true);
        else
        {
            canvas.DrawLine(new(x + 4, 27), new(x + 24, 47), color, 3.2f, true);
            canvas.DrawLine(new(x + 4, 47), new(x + 24, 27), color, 3.2f, true);
        }
        canvas.Text(label, x + 46, 37, available, 27, theme.Bold, color);
        canvas.KeyHint(hint, area.Size.X - 70, 16);
    }

    private void Fail(Exception error)
    {
        GD.PushWarning($"[Endfield-UI] Restoring {kind} dialog: {error.GetType().Name}");
        Dispose();
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        tree.ProcessFrame -= Update;
        popup.TreeExiting -= Dispose;
        restore.Dispose();
        if (GodotObject.IsInstanceValid(canvas))
        {
            canvas.Draw -= Paint;
            canvas.Visible = false;
            canvas.QueueFree();
        }
    }
}
