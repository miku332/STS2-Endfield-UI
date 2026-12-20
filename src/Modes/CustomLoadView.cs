using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using MegaCrit.Sts2.Core.Nodes.Screens.CustomRun;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using static SpireSelect.UiTheme;

namespace SpireSelect.Modes;

internal sealed class CustomLoadView : CustomScreen
{
    private readonly LoadRunLobby lobby;
    private readonly List<PartyMember> members;
    private readonly ulong? host;
    private readonly Control? waiting;
    private bool Waiting => waiting?.Visible ?? cancel.IsEnabled;
    private readonly NBackButton cancel;
    private readonly string act, floor, duration, level, mode, seed;
    private int connected;
    private ButtonState startState, cancelState;
    protected override Rect2 BackBox => back.IsEnabled ? layout.Back : new(-600, -600, 162, 70);

    public CustomLoadView(NCustomRunLoadScreen screen, bool zh) : this(screen,
        AccessTools.Field(typeof(NCustomRunLoadScreen), "_lobby")?.GetValue(screen) as LoadRunLobby
            ?? throw new InvalidOperationException("Missing custom load lobby"), zh) { }

    public CustomLoadView(NSubmenu screen, LoadRunLobby lobby, bool zh) : base(screen, zh)
    {
        this.lobby = lobby;
        var run = lobby.Run;
        if (run.Players.Count is < 1 or > PartyMember.Capacity)
            throw new InvalidOperationException("Unsupported saved party size");
        members = PartyMember.FromSave(lobby);
        host = HostId(lobby.NetService);
        if (screen is NCustomRunLoadScreen) waiting = screen.GetNode<Control>("%ReadyAndWaitingPanel");
        cancel = screen.GetNode<NBackButton>("UnreadyButton");
        act = (run.CurrentActIndex + 1).ToString("00");
        floor = run.FloorReached.ToString("00");
        duration = Duration(run.RunTime);
        var difficulty = screen.GetNode<RichTextLabel>("%AscensionPanel/HBoxContainer/AscensionDescription/Description");
        level = $"{run.Ascension:00}   {difficulty.GetParsedText().Split('\n', 2)[0]}".TrimEnd();
        mode = NCustomGameModeDropdown.GetGameModeLoc(run.GameMode).GetFormattedText();
        seed = string.IsNullOrEmpty(run.SerializableRng.Seed) ? "—" : run.SerializableRng.Seed;
    }

    public static string Duration(long seconds) => $"{seconds / 3600:00}:{seconds / 60 % 60:00}:{seconds % 60:00}";

    protected override void Mount()
    {
        var character = members[0].Character;
        bool shared = screen is NMultiplayerLoadGameScreen;
        MountCommon(() => PaintPartyCaption(character.Title.GetFormattedText(), character.Title.LocEntryKey),
            shared ? lobby.Run : null);
        portrait.Show(character);
        string[] panels = shared
            ? ["SubViewportContainer", "InfoPanel", "AscensionPanel", "RemotePlayerLoadContainer", "NinePatchRect"]
            : ["LeftContainer", "%ReadyAndWaitingPanel"];
        foreach (string path in panels)
        {
            var node = screen.GetNode<Control>(path);
            restore.Fade(node);
            var behavior = node.MouseBehaviorRecursive;
            restore.Remember(node, () => node.MouseBehaviorRecursive = behavior);
            node.MouseBehaviorRecursive = Control.MouseBehaviorRecursiveEnum.Disabled;
        }
        restore.Fade(cancel);
        restore.Geometry(cancel);
        cancel.PivotOffset = Vector2.Zero;
        if (shared) GD.Print($"[Endfield-UI] Custom resume via MultiplayerLoadScreen: {selected.Count} active modifiers");
    }

    protected override void Refresh(Vector2 mouse, bool resized, ref HashCode hash)
    {
        if (resized) ResizeCommon(true);
        connected = PartyMember.RefreshSaved(members, lobby.Players);
        foreach (var member in members) hash.Add(member);
        hash.Add(Waiting);
        hash.Add(portrait.Empty);
        float seconds = (float)screen.GetProcessDeltaTime();
        ButtonState Step(NButton button, Rect2 box, ButtonState state) => state.Step(button.IsEnabled,
            ModeLayout.Highlighted(box, mouse, directional, button.HasFocus(), button.IsEnabled),
            ButtonPatch.Pressed(button), seconds, ButtonPatch.Motion);
        startState = Step(start, Page.Start, startState);
        cancelState = Step(cancel, Page.Unready, cancelState);
        hash.Add(start.IsEnabled);
        hash.Add(cancel.IsEnabled);
        hash.Add(startState);
        hash.Add(cancelState);
    }

    protected override void AlignContent()
    {
        portrait.Align(new(166, -6), .47f);
        Fit(scroll.Scrollbar, Page.Track);
        Place(start, start.IsEnabled ? Page.Start : new(-600, -600, 290, 72), Vector2.Zero);
        Place(cancel, cancel.IsEnabled ? Page.Unready : new(-600, -600, 210, 70), Vector2.Zero);
    }

    protected override void Backdrop() => PaintStage(true, members[0].Character);

    protected override void PaintContent()
    {
        canvas.DrawSetTransform(new(layout.Left, layout.Page.Top));
        canvas.MenuHeader(zh, "// RESUME CUSTOM RUN", "自定模式读档", "Resume Custom Run", zh ? 410 : 504);
        PaintHeader(true, null);
        PaintRoster(canvas, Page, zh, members, host, false, connected);
        float top = layout.Page.Top, x = Page.Stage.Position.X;
        void Stat(string cn, string en, string value, float offset, float width)
        {
            canvas.Text(zh ? cn : en, x + offset, top + 548, width, 20, theme.Bold);
            if (zh) canvas.Text("// " + en.ToUpperInvariant(), x + offset + cn.Length * 20 + 14, top + 549, width - 56, 13, theme.Label, Muted);
            canvas.Text(value, x + offset, top + 598, width, 46, theme.Number);
        }
        Stat("阶段", "Act", act, 0, 155);
        Stat("楼层", "Floor", floor, 200, 200);
        Stat("游戏时长", "Time", duration, 452, 308);
        foreach (float offset in new[] { 163, 412 })
            canvas.DrawLine(new(x + offset, top + 535), new(x + offset, top + 624), Rule);
        canvas.DrawRect(new(x, top + 667, 760, 3), Ink);
        void Option(string cn, string en, float inset, string text, float y, float bottom)
        {
            OptionLabel(cn, en, y, inset);
            canvas.Text(text, x + 365, y, 395, 23, theme.Bold, Ink, HorizontalAlignment.Right);
            canvas.DrawLine(new(x, top + bottom), new(x + 760, top + bottom), Rule);
        }
        Option("进阶等级", "Ascension", 117, level, Page.Level.GetCenter().Y, 755);
        Option("游戏模式", "Game mode", 117, mode, Page.Mode.GetCenter().Y, 842);
        Option("种子", "Seed", 67, seed, Page.Seed.GetCenter().Y, 928);
    }

    protected override void PaintFooterContent()
    {
        PaintUnready(canvas, Page, zh, cancel, cancelState);
        PaintCommands(zh ? "仅本局存档中的玩家可以加入。" : "Only players from this save can join.",
            cancel.IsEnabled, Waiting, true, null, startState);
    }
}
