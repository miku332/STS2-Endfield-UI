using Godot;
using static SpireSelect.UiTheme;

namespace SpireSelect.Modes;

internal static class PartyDrawing
{
    public static void PartyRow(this Control canvas, Rect2 box, PartyMember member, bool local, bool zh, bool compact = false, bool host = false)
    {
        float x = box.Position.X, y = box.GetCenter().Y, end = box.End.X;
        if (member.Character.IconTexture is { } icon)
        {
            float side = Math.Min(52, box.Size.Y - 8);
            var size = icon.GetSize() * (side / Math.Max(1, Math.Max(icon.GetWidth(), icon.GetHeight())));
            canvas.DrawTextureRect(icon, new(new Vector2(x + 26, y) - size / 2, size), false, new Color(Colors.White, member.Connected ? 1 : .5f));
        }
        float nameX = x + 67, room = end - nameX - (compact && zh ? 100 : 130);
        string tag = (local, host) switch
        {
            (true, true) => zh ? "你 · 房主" : "You · Host",
            (false, true) => zh ? "房主" : "Host",
            (true, false) => zh ? "你" : "You",
            _ => ""
        };
        float tagWidth = host ? Shared.Bold.GetStringSize(tag, fontSize: 14).X + 14 : zh ? 25 : 44;
        float nameWidth = tag.Length > 0 ? room - tagWidth - 10 : room;
        canvas.Text(member.Name, nameX, y - 12, nameWidth, 22, Shared.Bold, member.Connected ? Ink : Muted);
        if (tag.Length > 0)
        {
            float tagX = nameX + Math.Min(nameWidth, Shared.Bold.GetStringSize(member.Name, fontSize: 22).X) + 10;
            canvas.DrawRect(new(tagX, y - 24, tagWidth, 24), Chip);
            canvas.Text(tag, tagX, y - 12, tagWidth, 14, Shared.Bold, Ink, HorizontalAlignment.Center);
        }
        canvas.Text(member.Character.Title.GetFormattedText(), nameX, y + 14, room, 15, Shared.Body, Muted);
        if (member.Connected) canvas.ReadyStatus(zh, member.Ready, end, y, compact);
        else canvas.Text(zh ? "—  未连接" : "—  Offline", end - 118, y, 118, 18, Shared.Body, Muted, HorizontalAlignment.Right);
        canvas.DrawLine(new(x, box.End.Y), box.End, Rule);
    }

    public static void InviteFriends(this Control canvas, Rect2 box, bool zh, bool enabled, ButtonState inviteState, Control? inviteHint)
    {
        float w = box.Size.X, h = box.Size.Y;
        float y = h / 2 + (inviteState.Pressed ? 3 : 0);
        canvas.DrawSetTransform(box.Position);
        canvas.Cut(new(Vector2.Zero, box.Size), enabled ? Ink : Chip, 14);
        float edge = w * Mathf.SmoothStep(0, 1, inviteState.Sweep);
        if (edge > w - 14) canvas.Cut(new(0, 0, edge, h), Yellow, edge - w + 14);
        else if (edge > 0) canvas.DrawRect(new(0, 0, edge, h), Yellow);
        canvas.DrawFeedback(box.Size, enabled, inviteState.Pressed);
        Color Foreground(float at) => !enabled ? Muted : edge > at ? Ink : Paper;
        canvas.DrawLine(new(20, y), new(40, y), Foreground(30), 2);
        canvas.DrawLine(new(30, y - 10), new(30, y + 10), Foreground(30), 2);
        canvas.Text(zh ? "邀请好友" : "Invite friends", 56, y, 260, 21, Shared.Bold, Foreground(98));
        if (inviteHint?.IsVisibleInTree() == true) canvas.KeyHint(inviteHint, w - 70, y - 21);
        else if (zh) canvas.Text("INVITE", w - 143, y, 122, 13, Shared.Label, Foreground(w - 54), HorizontalAlignment.Right);
        canvas.DrawSetTransform(Vector2.Zero);
    }

    public static void ReadyStatus(this Control canvas, bool zh, bool ready, float end, float y, bool compact = false)
    {
        if (ready && compact)
        {
            canvas.DrawRect(new(end - 84, y - 11.5f, 23, 23), Yellow);
            canvas.DrawPolyline([new(end - 79, y), new(end - 74, y + 5), new(end - 67, y - 7)], Ink, 2, true);
            canvas.Text(zh ? "已准备" : "Ready", end - 56, y, 56, 17, Shared.Bold, Ink, HorizontalAlignment.Right);
        }
        else if (ready)
        {
            canvas.DrawRect(new(end - 98, y - 17, 98, 34), Yellow);
            canvas.DrawPolyline([new(end - 86, y), new(end - 81, y + 5), new(end - 71, y - 5)], Ink, 2, true);
            canvas.Text(zh ? "已准备" : "Ready", end - 66, y, 56, 17, Shared.Bold, Ink, HorizontalAlignment.Center);
        }
        else
        {
            float width = zh ? 52 : 88;
            canvas.DrawRect(new(end - width - 22, y - 6, 12, 12), Rule, false, 2);
            canvas.Text(zh ? "未准备" : "Not ready", end - width, y, width, 17, Shared.Body, Muted, HorizontalAlignment.Right);
        }
    }

    public static void Embark(this Control canvas, Rect2 box, ButtonState state, bool enabled, bool zh, bool multiplayer,
        string? label = null, bool checkmark = false)
    {
        canvas.Cut(box, enabled ? Yellow : KeyFill, 17);
        var ink = enabled ? Ink : Rule;
        if (state.Sweep > 0) canvas.DrawRect(new(box.Position, new(7, box.Size.Y * state.Sweep)), Ink);
        float y = box.GetCenter().Y + (state.Pressed ? 3 : 0), x = box.Position.X + 33;
        if (zh) canvas.Text(multiplayer ? "READY" : "EMBARK", x, y - 16, 180, 12, Shared.Label, ink);
        canvas.Text(label ?? (multiplayer ? zh ? "准备" : "Ready" : zh ? "开始挑战" : "Embark"), x, y + (zh ? 9 : 0), 180, 27, Shared.Bold, ink);
        float tip = box.End.X - 36;
        if (checkmark)
        {
            canvas.DrawPolyline([new(tip - 35, y), new(tip - 24, y + 11), new(tip, y - 13)], ink, 4, true);
            return;
        }
        canvas.DrawLine(new(tip - 39, y), new(tip, y), ink, 3);
        canvas.DrawPolyline([new(tip - 14, y - 13), new(tip, y), new(tip - 14, y + 13)], ink, 3, true);
    }
}
