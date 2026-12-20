using Godot;
using MegaCrit.Sts2.Core.Nodes.CommonUi;

namespace SpireSelect;

// Draw on the native bar. Its visibility, mouse capture and coordinate system stay in charge.
internal static class DarkScrollbar
{
    public static float Progress(float position, float travel) =>
        travel > 0 ? Math.Clamp(position / travel, 0, 1) : 0;

    public static bool Highlight(bool hovered, bool dragging, bool directional) =>
        dragging || (hovered && !directional);

    public static Action Attach(Control bar, Control grip, Restore restore, Func<float> progress,
        Func<bool> dragging, Action<Exception> fail, float inset = 0)
    {
        // Both native controls animate the grip. Preserve their transforms and Modulate changes.
        var tint = grip.SelfModulate;
        restore.Remember(grip, () => grip.SelfModulate = tint);
        grip.SelfModulate = Colors.Transparent;
        (float Ratio, bool Hot) last = default;
        (float, bool) Read()
        {
            var mouse = bar.GetViewport().GuiGetHoveredControl();
            bool hovered = mouse == bar || (mouse != null && bar.IsAncestorOf(mouse));
            return (progress(), Highlight(hovered, dragging(), NControllerManager.Instance?.IsUsingDirectionalNavigation == true));
        }
        void Draw()
        {
            try
            {
                var height = bar.Size.Y - 2 * inset;
                if (height <= 0) return;
                last = Read();
                bar.ScrollTrack(new(0, inset, bar.Size.X, height), last.Ratio,
                    Math.Min(grip.Size.Y / height, 1), dark: true, hot: last.Hot);
            }
            catch (Exception error) { fail(error); }
        }
        bar.Draw += Draw;
        restore.Remember(bar, () => { bar.Draw -= Draw; bar.QueueRedraw(); });
        bar.QueueRedraw();
        return () =>
        {
            if (bar.IsVisibleInTree() && last != Read()) bar.QueueRedraw();
        };
    }
}
