using Godot;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;
using SpireSelect.Modes;
using static SpireSelect.UiTheme;

namespace SpireSelect.Selection;

internal sealed partial class SelectionView
{
    private readonly List<PartyMember> members = new(PartyMember.Capacity);
    private NInvitePlayersButton? invite;
    private Control? inviteHint;
    private ButtonState inviteState;
    private bool showInvite;

    private void MountParty()
    {
        invite = players.GetNodeOrNull<NInvitePlayersButton>("Container/InviteButtonContainer/InviteButton")
            ?? throw new InvalidOperationException("Missing party invitation button");
        inviteHint = invite.GetNodeOrNull<Control>("HotkeyIcon");
        // Leave visibility, platform support, shortcuts and release handling to the game.
        restore.Fade(players);
        restore.Geometry(invite);
        invite.PivotOffset = Vector2.Zero;
        var teamInput = players.MouseBehaviorRecursive;
        var buttonInput = invite.MouseBehaviorRecursive;
        restore.Remember(players, () => players.MouseBehaviorRecursive = teamInput);
        restore.Remember(invite, () => invite.MouseBehaviorRecursive = buttonInput);
        players.MouseBehaviorRecursive = Control.MouseBehaviorRecursiveEnum.Disabled;
        invite.MouseBehaviorRecursive = Control.MouseBehaviorRecursiveEnum.Enabled;
        RenderingServer.FramePreDraw += AlignPartyControls;
    }

    private void UpdateParty(ref HashCode hash)
    {
        if (invite == null) return;
        PartyMember.RefreshLive(members, lobby);
        hash.Add(members.Count);
        foreach (var member in members) hash.Add(member);
        showInvite = members.Count > 0 && invite.IsVisibleInTree();
        bool enabled = showInvite && invite.IsEnabled && NModalContainer.Instance?.OpenModal == null;
        bool hot = ModeLayout.Highlighted(surface.Invite(members.Count), overlay.GetLocalMousePosition(),
            NControllerManager.Instance?.IsUsingDirectionalNavigation == true, invite.HasFocus(), enabled);
        inviteState = inviteState.Step(enabled, hot, enabled && ButtonPatch.Pressed(invite),
            (float)screen.GetProcessDeltaTime(), motion);
        hash.Add(showInvite);
        hash.Add(invite.IsEnabled);
        hash.Add(inviteHint?.IsVisibleInTree());
        hash.Add(inviteState);
        if (showInvite) FitInvite(invite);
    }

    // FlowContainer may move the button's parent again after a player joins or leaves.
    private void AlignPartyControls()
    {
        if (disposed || selected == null || invite == null || !screen.IsVisibleInTree()) return;
        try
        {
            if (sideParty) AlignActions();
            if (showInvite) FitInvite(invite);
        }
        catch (Exception error) { fail(error); }
    }

    private void FitInvite(NInvitePlayersButton button)
    {
        var box = surface.InviteBounds(members.Count, button.GetParent<Control>().GetGlobalTransform(), overlay.GetGlobalTransform());
        var scale = box.Size / button.Size.Max(Vector2.One);
        if (!button.Position.IsEqualApprox(box.Position)) button.Position = box.Position;
        if (!button.Scale.IsEqualApprox(scale)) button.Scale = scale;
    }

    private void PaintParty()
    {
        var head = surface.PartyHeader;
        float x = head.Position.X, y = head.GetCenter().Y, end = head.End.X;
        float bottom = showInvite ? surface.Invite(members.Count).End.Y : surface.PartyRow(members.Count - 1).End.Y;
        overlay.DrawRect(new(x - 8, head.Position.Y, head.Size.X + 16, bottom - head.Position.Y + 8), Sheet);
        overlay.Text(zh ? "队伍成员" : "Party members", x, y, 275, 29, theme.Bold);
        if (zh) overlay.Text("// PARTY", x + 132, y + 5, 134, 14, theme.Label, Muted);
        overlay.Text(members.Count.ToString(), end - 76, y, 40, 28, theme.Number, Ink, HorizontalAlignment.Right);
        overlay.Text($"/ {PartyMember.Capacity}", end - 34, y + 3, 34, 19, theme.Number, Muted, HorizontalAlignment.Right);
        overlay.DrawRect(new(x, head.End.Y - 3, head.Size.X, 3), Ink);
        for (int i = 0; i < members.Count; i++)
            overlay.PartyRow(surface.PartyRow(i), members[i], i == 0, zh, compact: true);
        if (showInvite) overlay.InviteFriends(surface.Invite(members.Count), zh, invite?.IsEnabled == true, inviteState, inviteHint);
    }
}
