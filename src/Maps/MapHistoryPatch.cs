using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Nodes.Screens.RunHistoryScreen;

namespace SpireSelect.Maps;

// The game has already selected the player, resolved room choices and formatted all rewards.
[HarmonyPatch(typeof(NHoverTipSet), nameof(NHoverTipSet.CreateAndShowMapPointHistory))]
internal static class MapHistoryPatch
{
    [HarmonyPostfix]
    private static void After(Control __0, NMapPointHistoryHoverTip __1, NHoverTipSet __result)
    {
        if (__0 is not (NMapPoint or NMapPointHistoryEntry or NBlitzTopBarMapPoint) ||
            LocManager.Instance?.Language is not ("zhs" or "eng") || !__1.IsNodeReady() || !__1.Visible ||
            __1.GetParent() is not VFlowContainer flow || flow.GetParent() != __result || flow.GetChildCount() != 1) return;

        var undo = new Restore();
        try
        {
            var panel = new Control { Name = "SpireMapHistory", MouseFilter = Control.MouseFilterEnum.Ignore };
            __result.AddChild(panel);
            undo.Remember(panel, () => { panel.Hide(); panel.QueueFree(); });
            if (panel.GetParent() != __result) throw new InvalidOperationException("Cannot attach map history");
            var view = new MapHistoryView(panel, __1);
            void Draw()
            {
                try { view.Draw(); }
                catch (Exception error) { Fallback(error); }
            }
            // The original callers position the set at different times, including deferred alignment.
            // Only move this display child, following the hovered point as the map scrolls.
            void Position()
            {
                try
                {
                    if (!GodotObject.IsInstanceValid(__0)) { Exit(); panel.Hide(); return; }
                    if (!__0.IsInsideTree()) { panel.Hide(); return; }
                    if (!panel.Visible) panel.Show();
                    var frame = MapHistoryLayout.Place(__0.GetGlobalRect(), panel.GetViewportRect().Size,
                        panel.Size, __0 is NBlitzTopBarMapPoint);
                    panel.Scale = Vector2.One * (frame.Size.X / panel.Size.X);
                    panel.GlobalPosition = frame.Position;
                }
                catch (Exception error) { Fallback(error); }
            }
            void Fallback(Exception error)
            {
                undo.Dispose();
                GD.PushWarning($"[Endfield-UI] Native map history restored: {error.GetType().Name}");
            }
            void Exit() => RenderingServer.FramePreDraw -= Position;
            panel.Draw += Draw;
            panel.TreeExiting += Exit;
            undo.Remember(panel, () => { panel.Draw -= Draw; panel.TreeExiting -= Exit; });
            undo.Remember(__1, __1.Show);
            __1.Hide();
            RenderingServer.FramePreDraw += Position;
            undo.Remember(Exit);
            panel.QueueRedraw();
        }
        catch (Exception error)
        {
            undo.Dispose();
            GD.PushWarning($"[Endfield-UI] Original map history retained: {error.GetType().Name}");
        }
    }
}
