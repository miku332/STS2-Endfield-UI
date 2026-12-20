using Godot;
using static SpireSelect.UiTheme;

namespace SpireSelect.Modes;

internal sealed partial class DailyView
{
    private void PaintParty()
    {
        var head = Page.PartyHeader;
        float x = head.Position.X, y = head.GetCenter().Y, end = head.End.X;
        canvas.Text(zh ? "队伍成员" : "Party members", x, y, 330, 29, theme.Bold);
        if (zh) canvas.Text("// PARTY", x + 132, y + 4, 168, 14, theme.Label, Muted);
        if (saved != null)
            canvas.Text(zh ? "已连接" : "Connected", end - 210, y + 2, 132, 17, theme.Body, Muted, Right);
        canvas.Text((saved != null ? connected : members.Count).ToString(), end - 86, y, 40, 28, theme.Number, Ink, Right);
        canvas.Text($"/ {(saved != null ? members.Count : PartyMember.Capacity)}", end - 42, y + 3, 42, 19, theme.Number, Muted, Right);
        canvas.DrawRect(new(x, head.End.Y - 2, head.Size.X, 2), Ink);

        for (int i = 0; i < members.Count; i++)
            canvas.PartyRow(Page.Member(i, members.Count, showInvite), members[i], i == 0, zh);

        if (showInvite) canvas.InviteFriends(Page.Invite(members.Count), zh, invite?.IsEnabled == true, inviteState, inviteHint);
        if (saved == null && members.Count == 1)
        {
            float top = showInvite ? Page.Invite(1).End.Y : Page.Member(0, 1, false).End.Y;
            string note = showInvite && invite?.IsEnabled == true
                ? zh ? "目前只有你一人，邀请好友一起挑战吧。" : "Invite friends to join your challenge."
                : zh ? "目前只有你一人。" : "You are the only player.";
            canvas.Text(note, x, top + 35, head.Size.X, 17, theme.Body, Muted);
        }
    }
}
