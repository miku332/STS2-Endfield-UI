using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.ControllerInput;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using MegaCrit.Sts2.Core.Nodes.Screens.CardLibrary;
using MegaCrit.Sts2.Core.Nodes.Screens.Bestiary;
using MegaCrit.Sts2.Core.Nodes.Screens.CustomRun;
using MegaCrit.Sts2.Core.Nodes.Screens.DailyRun;
using MegaCrit.Sts2.Core.Nodes.Screens.Dread;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using MegaCrit.Sts2.Core.Nodes.Screens.ProfileScreen;
using MegaCrit.Sts2.Core.Nodes.Screens.PotionLab;
using MegaCrit.Sts2.Core.Nodes.Screens.RelicCollection;
using MegaCrit.Sts2.Core.Nodes.Screens.RunHistoryScreen;
using MegaCrit.Sts2.Core.Nodes.Screens.StatsScreen;
using MegaCrit.Sts2.Core.Saves;

namespace SpireSelect;

[HarmonyPatch]
internal static class ButtonPatch
{
    // Only the actual removal confirmation gets the warning treatment. Keep it on the
    // native button so its animation, hit area and hotkey hint share one transform.
    private static readonly ConditionalWeakTable<NButton, Func<bool>> Removals = new();
    internal static void MarkRemoval(NButton button, Func<bool> selected, Restore undo)
    {
        Removals.Add(button, selected);
        undo.Remember(() => Removals.Remove(button));
    }

    private static readonly System.Reflection.FieldInfo? DownField = AccessTools.Field(typeof(NClickableControl), "_isPressed");
    private static readonly System.Reflection.PropertyInfo? Focus = AccessTools.Property(typeof(NClickableControl), "IsFocused");
    private static readonly System.Reflection.PropertyInfo? Hotkeys = AccessTools.Property(typeof(NButton), "Hotkeys");
    private static readonly bool Reduced = System.Environment.GetEnvironmentVariable("SPIRESELECT_REDUCE_MOTION") == "1";

    public static bool Motion => !Reduced && SaveManager.Instance.PrefsSave.ScreenShakeOptionIndex != 0;
    public static bool Focused(NButton button) => Focus?.GetValue(button) is true;
    public static bool Pressed(NButton button)
    {
        // Releasing a drag outside the control can leave the native press flag set.
        if (!button.IsEnabled || DownField?.GetValue(button) is not true) return false;
        bool action = Input.IsActionPressed(MegaInput.select) ||
            (Hotkeys?.GetValue(button) is string[] bindings &&
                bindings.Any(key => InputMap.HasAction(key) && Input.IsActionPressed(key)));
        return ButtonState.Held(Focused(button), Input.IsMouseButtonPressed(MouseButton.Left), action);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(NBackButton), nameof(NBackButton._Ready))]
    private static void Back(NBackButton __instance) => Mount(__instance, __instance.Name.ToString() switch
    {
        "Back" or "BackButton" or "Close" => ButtonRole.Back,
        "Cancel" or "PreviewCancel" => ButtonRole.Cancel,
        "UnreadyButton" => ButtonRole.Unready,
        _ => null
    });

    [HarmonyPostfix, HarmonyPatch(typeof(NConfirmButton), nameof(NConfirmButton._Ready))]
    private static void Confirm(NConfirmButton __instance)
    {
        if (__instance.Name.ToString() is "ConfirmButton" or "Confirm" or "PreviewConfirm" or "SelectModeConfirmButton")
            Mount(__instance, ButtonRole.Confirm);
    }

    private static void Mount(NButton button, ButtonRole? role)
    {
        if (role == null || !UiScope.IsGameType(button.GetType())) return;
        var parent = button.GetParent();
        if (parent is NSubmenu && !UiScope.IsGameType(parent.GetType())) return;
        if (parent is NCharacterSelectScreen or NDreadScreen or NSingleplayerSubmenu
            or NCustomRunScreen or NCustomRunLoadScreen or NDailyRunScreen or NDailyRunLoadScreen or NProfileScreen or NMultiplayerSubmenu or NMultiplayerHostSubmenu or NJoinFriendScreen or NCompendiumSubmenu or NCardLibrary or NRelicCollection or NPotionLab or NBestiary or NStatsScreen or NRunHistory) return;
        var language = LocManager.Instance?.Language;
        if (language is not ("zhs" or "eng")) return;
        var restore = new Restore();
        try
        {
            if (button.GetNodeOrNull<Control>("Image/HotkeyIcon") is not { } hint ||
                button.GetNodeOrNull<TextureRect>("Image/Icon") is not { } icon ||
                button.GetNodeOrNull<TextureRect>("Image") is not { } image ||
                button.GetNodeOrNull<TextureRect>("Shadow") is not { } shadow ||
                button.GetNodeOrNull<TextureRect>("Outline") is not { } outline) return;

            var players = role == ButtonRole.Confirm && parent.HasNode("UnreadyButton")
                ? (parent.FindChild("RemotePlayerContainer", true, false) ??
                    parent.FindChild("RemotePlayerLoadContainer", true, false)) as Control : null;
            var tree = button.GetTree();
            var state = new ButtonState();
            int last = 0;
            bool active = false;
            ButtonRole current = role.Value;

            // Keep the stock input target, slide animation and live hotkey binding.
            foreach (var part in new[] { shadow, outline, image, icon })
            {
                var color = part.SelfModulate;
                restore.Remember(part, () => part.SelfModulate = color);
                part.SelfModulate = Colors.Transparent;
            }
            restore.Fade(hint);
            void Fail(Exception error)
            {
                restore.Dispose();
                GD.PushWarning($"[Endfield-UI] Restoring {button.GetType().Name}: {error.GetType().Name}");
            }
            void Paint()
            {
                try
                {
                    var area = ButtonState.VisibleArea(button is NBackButton, hint.IsVisibleInTree());
                    button.DrawAction(area, current, state, button.IsEnabled, language == "zhs");
                    button.KeyHint(hint, area.GetCenter().X - 24, 68);
                }
                catch (Exception error) { Fail(error); }
            }
            void Update()
            {
                try
                {
                    if (!button.IsVisibleInTree() || !button.GetGlobalRect().Intersects(button.GetViewportRect()))
                    {
                        active = false;
                        return;
                    }
                    bool hot = Focused(button);
                    state = state.Step(button.IsEnabled, hot, Pressed(button), (float)button.GetProcessDeltaTime(), Motion);
                    current = GodotObject.IsInstanceValid(players) && players!.IsVisibleInTree() ? ButtonRole.Ready : role.Value;
                    if (role == ButtonRole.Confirm && Removals.TryGetValue(button, out var selected) && selected())
                        current = ButtonRole.Remove;
                    int hash = HashCode.Combine(state, current, button.IsEnabled, hint.Visible, NControllerManager.Instance?.InputType);
                    if (!active || last != hash) button.QueueRedraw();
                    active = true;
                    last = hash;
                }
                catch (Exception error) { Fail(error); }
            }
            button.Draw += Paint;
            tree.ProcessFrame += Update;
            button.TreeExiting += restore.Dispose;
            restore.Remember(button, () =>
            {
                button.Draw -= Paint;
                button.TreeExiting -= restore.Dispose;
                button.QueueRedraw();
            });
            restore.Remember(tree, () => tree.ProcessFrame -= Update);
            Update();
        }
        catch (Exception error)
        {
            restore.Dispose();
            GD.PushWarning($"[Endfield-UI] Original button retained: {error.GetType().Name}");
        }
    }
}
