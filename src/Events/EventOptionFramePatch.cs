using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Events;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;

namespace SpireSelect.Events;

[HarmonyPatch(typeof(NEventOptionButton), nameof(NEventOptionButton._Ready))]
internal static class EventOptionFramePatch
{
    public static bool Supports(EventLayoutType layout, string? language) =>
        layout is EventLayoutType.Ancient or EventLayoutType.Combat && language is "zhs" or "eng";

    [HarmonyPostfix]
    private static void AfterReady(NEventOptionButton __instance)
    {
        var button = __instance;
        if (button.Event is not { } model || model.GetType().Assembly != typeof(EventModel).Assembly) return;
        var layout = model.LayoutType;
        if (!Supports(layout, LocManager.Instance?.Language)) return;

        var undo = new Restore();
        void Fallback(Exception error)
        {
            undo.Dispose();
            GD.PushWarning($"[Endfield-UI] Original event option retained: {error.GetType().Name}");
        }
        void Refresh(NClickableControl _) => button.QueueRedraw();
        void Draw()
        {
            try
            {
                EventOptionFrame.Draw(button, button.IsEnabled && !button.Option.IsLocked && ButtonPatch.Focused(button));
            }
            catch (Exception error) { Fallback(error); }
        }

        try
        {
            // Draw on the native button so page changes and combat hide the frame with it.
            // Combat uses the standard button scene, which has a separate shadow.
            var image = EventView.Need<NinePatchRect>(button, "Image");
            var outline = EventView.Need<NinePatchRect>(button, "Outline");
            var danger = EventView.Need<NinePatchRect>(button, "RedFlash");
            var confirm = EventView.Need<NinePatchRect>(button, "BlueFlash");
            if (layout == EventLayoutType.Combat)
                EventView.Set(undo, EventView.Need<NinePatchRect>(button, "Shadow"), "self_modulate", Colors.Transparent);
            EventView.Set(undo, image, "self_modulate", Colors.Transparent);
            EventView.Set(undo, outline, "self_modulate", Colors.Transparent);
            EventView.Set(undo, danger, "show_behind_parent", true);
            EventView.Set(undo, confirm, "show_behind_parent", true);

            button.Focused += Refresh;
            undo.Remember(button, () => button.Focused -= Refresh);
            button.Unfocused += Refresh;
            undo.Remember(button, () => button.Unfocused -= Refresh);
            button.Draw += Draw;
            undo.Remember(button, () => { button.Draw -= Draw; button.QueueRedraw(); });
            button.QueueRedraw();
        }
        catch (Exception error) { Fallback(error); }
    }
}
