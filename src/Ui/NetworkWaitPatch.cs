using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;

namespace SpireSelect;

// Both the loading screen and the run own an overlay. The game chooses which one
// to show and keeps its existing input blocker and position below the run menu.
[HarmonyPatch(typeof(NMultiplayerTimeoutOverlay), nameof(NMultiplayerTimeoutOverlay.Initialize))]
internal static class NetworkWaitPatch
{
    private const string Layer = "SpireNetworkWait";

    private static void Postfix(NMultiplayerTimeoutOverlay __instance, INetGameService __0)
    {
        if (__0 is not NetClientGameService) return;
        try
        {
            var overlay = __instance;
            if (overlay.HasNode(Layer) || overlay.GetNodeOrNull<ColorRect>("ColorRect") == null ||
                overlay.GetNodeOrNull<Label>("%Title") is not { } title ||
                overlay.GetNodeOrNull<RichTextLabel>("%Description") is not { } description ||
                overlay.GetNodeOrNull<TextureRect>("%Icon") is not { } icon) return;
            var canvas = new Control { Name = Layer, MouseFilter = Control.MouseFilterEnum.Ignore };
            var restore = new Restore();
            bool zh = false;
            string heading = "", message = "";
            void Paint()
            {
                try { NetworkPaint.Wait(canvas, zh, heading, message); }
                catch (Exception e)
                {
                    restore.Dispose();
                    GD.PushWarning($"[Endfield-UI] Original network wait restored: {e.GetType().Name}");
                }
            }
            void Refresh()
            {
                restore.Dispose();
                if (!canvas.IsVisibleInTree()) return;
                try
                {
                    var language = LocManager.Instance?.Language;
                    if (language is not ("zhs" or "eng")) return;
                    zh = language == "zhs";
                    // The run overlay may still contain its English scene placeholders.
                    heading = new LocString("main_menu_ui", "TIMEOUT_OVERLAY.title").GetFormattedText();
                    message = new LocString("main_menu_ui", "TIMEOUT_OVERLAY.description").GetFormattedText()
                        .Replace("[thinky_dots]", "").Replace("[/thinky_dots]", "");
                    if (string.IsNullOrWhiteSpace(heading) || string.IsNullOrWhiteSpace(message) ||
                        message.Contains('[') || message.Contains('\n')) return;
                    restore.Fade(title);
                    restore.Fade(description);
                    restore.Fade(icon);
                    canvas.Draw += Paint;
                    restore.Remember(canvas, () => { canvas.Draw -= Paint; canvas.QueueRedraw(); });
                    canvas.QueueRedraw();
                }
                catch (Exception e)
                {
                    restore.Dispose();
                    GD.PushWarning($"[Endfield-UI] Original network wait retained: {e.GetType().Name}");
                }
            }
            overlay.AddChild(canvas);
            canvas.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            canvas.VisibilityChanged += Refresh;
            canvas.TreeExiting += restore.Dispose;
            canvas.Resized += canvas.QueueRedraw;
            Refresh();
        }
        catch (Exception e) { GD.PushWarning($"[Endfield-UI] Network wait: {e.GetType().Name}"); }
    }
}
