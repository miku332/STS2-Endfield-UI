using Godot;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Screens.CustomRun;
using static SpireSelect.UiTheme;

namespace SpireSelect.Modes;

internal sealed partial class CustomView
{
    private readonly CustomParty? party;
    private bool Guest => party?.Guest == true;
    protected override Rect2 BackBox => party != null && !back.IsEnabled ? new(-600, -600, 162, 70) : layout.Back;

    private sealed class CustomParty
    {
        private readonly StartRunLobby lobby;
        private readonly Control team, waiting;
        private readonly Control? inviteHint;
        private readonly List<PartyMember> members = new(PartyMember.Capacity);
        private readonly ulong? host;
        private readonly Control.MouseFilterEnum cancelFilter;
        private ButtonState inviteState, cancelState;
        public NInvitePlayersButton Invite { get; }
        public NBackButton Unready { get; }
        public bool Guest { get; }
        public bool ShowInvite { get; private set; }
        public bool Waiting => waiting.Visible;

        public CustomParty(NCustomRunScreen screen, Control team)
        {
            this.team = team;
            lobby = screen.Lobby;
            Guest = lobby.NetService.Type == NetGameType.Client;
            host = HostId(lobby.NetService);
            Invite = team.GetNodeOrNull<NInvitePlayersButton>("%InviteButton")
                ?? throw new InvalidOperationException("Missing custom lobby invitation button");
            inviteHint = Invite.GetNodeOrNull<Control>("HotkeyIcon");
            waiting = screen.GetNodeOrNull<Control>("%ReadyAndWaitingPanel")
                ?? throw new InvalidOperationException("Missing custom lobby waiting panel");
            Unready = screen.GetNodeOrNull<NBackButton>("UnreadyButton")
                ?? throw new InvalidOperationException("Missing custom lobby cancel button");
            cancelFilter = Unready.MouseFilter;
        }

        public void Mount(Restore restore)
        {
            restore.Fade(team);
            restore.Fade(waiting);
            restore.Fade(Unready);
            restore.Geometry(Unready);
            restore.Geometry(Invite);
            Invite.PivotOffset = Vector2.Zero;
            Unready.PivotOffset = Vector2.Zero;
            restore.Remember(Unready, () => Unready.MouseFilter = cancelFilter);
            // Lobby entries may be added after mounting. Keep only the native invite target interactive.
            foreach (var node in new Control[] { team, waiting, Invite })
            {
                var filter = node.MouseBehaviorRecursive;
                restore.Remember(node, () => node.MouseBehaviorRecursive = filter);
                node.MouseBehaviorRecursive = node == Invite ? Control.MouseBehaviorRecursiveEnum.Enabled
                    : Control.MouseBehaviorRecursiveEnum.Disabled;
            }
        }

        public void Refresh(CustomLayout page, Vector2 mouse, bool directional, float seconds, ref HashCode hash)
        {
            if (lobby.NetService.IsConnected) PartyMember.RefreshLive(members, lobby);
            else members.Clear();
            hash.Add(members.Count);
            foreach (var member in members) hash.Add(member);
            ShowInvite = members.Count > 0 && Invite.IsVisibleInTree();
            Unready.MouseFilter = Unready.IsEnabled ? cancelFilter : Control.MouseFilterEnum.Ignore;
            ButtonState Update(ButtonState state, NButton button, Rect2 box)
            {
                bool enabled = button.IsEnabled && button.IsVisibleInTree();
                bool hot = ModeLayout.Highlighted(box, mouse, directional, button.HasFocus(), enabled);
                return state.Step(enabled, hot, enabled && ButtonPatch.Pressed(button), seconds, ButtonPatch.Motion);
            }
            inviteState = Update(inviteState, Invite, page.Invite);
            cancelState = Update(cancelState, Unready, page.Unready);
            hash.Add(ShowInvite);
            hash.Add(Waiting);
            hash.Add(Invite.IsEnabled);
            hash.Add(Unready.IsEnabled);
            hash.Add(inviteHint?.IsVisibleInTree());
            hash.Add(inviteState);
            hash.Add(cancelState);
        }

        public void Paint(Control canvas, CustomLayout page, bool zh)
        {
            PaintRoster(canvas, page, zh, members, host, ShowInvite);
            if (ShowInvite) canvas.InviteFriends(page.Invite, zh, Invite.IsEnabled, inviteState, inviteHint);
        }

        public void PaintCancel(Control canvas, CustomLayout page, bool zh) =>
            PaintUnready(canvas, page, zh, Unready, cancelState);
    }
}

internal abstract partial class CustomScreen
{
    protected static ulong? HostId(INetGameService service) => service switch
    {
        NetClientGameService { IsConnected: true } client => client.HostNetId,
        { Type: NetGameType.Host } => service.NetId,
        _ => null
    };

    protected static void PaintRoster(Control canvas, CustomLayout page, bool zh, List<PartyMember> members,
        ulong? host, bool invite, int? connected = null)
    {
        var head = page.PartyHeader;
        float x = head.Position.X, end = head.End.X, y = head.GetCenter().Y;
        canvas.Text(zh ? "队伍成员" : "Party members", x, y, 246, 28, Shared.Bold);
        if (zh) canvas.Text("// PARTY", x + 124, y + 5, 102, 14, Shared.Label, Muted);
        if (connected.HasValue && zh) canvas.Text("已连接", end - 122, y + 4, 56, 16, Shared.Body, Muted, HorizontalAlignment.Right);
        int total = connected.HasValue ? members.Count : PartyMember.Capacity;
        canvas.Text((connected ?? members.Count).ToString(), end - 76, y, 40, 28, Shared.Number, Ink, HorizontalAlignment.Right);
        canvas.Text($"/ {total}", end - 34, y + 3, 34, 19, Shared.Number, Muted, HorizontalAlignment.Right);
        canvas.DrawRect(new(x, head.End.Y - 3, head.Size.X, 3), Ink);
        for (int i = 0; i < members.Count; i++)
            canvas.PartyRow(page.Member(i, members.Count, invite), members[i], i == 0, zh,
                compact: true, host: members[i].Id == host);
    }

    protected static void PaintUnready(Control canvas, CustomLayout page, bool zh, NBackButton button, ButtonState state)
    {
        if (!button.IsEnabled) return;
        canvas.DrawAction(page.Unready, ButtonRole.Unready, state, true, zh, true);
        canvas.KeyHint(button.GetNodeOrNull<Control>("%HotkeyIcon"), page.Unready.End.X + 12, page.Unready.GetCenter().Y - 21);
    }
}
