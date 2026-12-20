using Godot;
using SpireSelect.Modes;
using static SpireSelect.UiTheme;

namespace SpireSelect.Selection;

internal sealed partial class SelectionView
{
    private void Footer()
    {
        float top = surface.FooterTop;
        overlay.DrawRect(surface.Footer, Bar);
        var x = start;
        foreach (var c in choices)
        {
            if (!c.Button.Visible) continue;
            var active = c == selected;
            float w = unit - spacing;
            float pad = active ? 4 : 0;
            float y = top + (active ? 14 : 22);
            var focused = Over(c.Button) && c.Button.IsEnabled;
            var color = active ? Yellow : focused ? Raised : KeyFill;
            overlay.Cut(new(x, y, w, active ? 156 : 140), color, Math.Min(11, w * .14f));
            if (c.Icon.Texture is { } icon)
            {
                var dest = new Rect2(x + pad, y + pad, w - pad * 2, active ? 114 : 105);
                var source = icon.GetSize();
                var region = dest.Size * Math.Min(source.X / dest.Size.X, source.Y / dest.Size.Y);
                float offset = c.Button.Character.Id.Entry switch
                {
                    "REGENT" => .70f,
                    "DEFECT" => .28f,
                    "RANDOM_CHARACTER" => .32f,
                    _ => .45f
                };
                var crop = new Rect2((source - region) * new Vector2(.5f, offset), region);
                overlay.DrawTextureRectRegion(icon, dest, crop, Colors.White);
            }
            var caption = c.Button.IsLocked ? (zh ? "未解锁" : "Locked") : c.Caption;
            overlay.Text(caption, x + 5, top + (active ? 151 : 144), w - 10, active ? 18 : 17,
                theme.Bold, active || focused ? Ink : Paper, HorizontalAlignment.Center);
            if (active)
                overlay.DrawColoredPolygon([new(x, y), new(x + 24, y), new(x, y + 18)], Yellow);
            if (c.Button.RemoteSelectedPlayers.Count > 0)
                overlay.DrawRect(new(x, y, w, 4), Paper);
            if (sideParty && waiting.Visible && !active)
                overlay.Cut(new(x, y, w, 140), new Color(Bar, .55f), Math.Min(11, w * .14f));
            x += unit;
        }
        var cancel = waiting.Visible;
        if (sideParty && cancel) PaintPartyWaiting();
        else if (cancel)
        {
            overlay.DrawRect(new(width / 2 - 292, top - 99, 584, 62), Bar);
            overlay.Text(zh ? "正在等待其他玩家…" : "Waiting for other players…", width / 2 - 284, top - 68, 568, 25, theme.Bold, Paper, HorizontalAlignment.Center);
        }
        if (back.IsEnabled)
        {
            overlay.DrawAction(new(72, top + 52, 164, 81), ButtonRole.Back, backState, true, zh, true);
            overlay.KeyHint(back.GetNodeOrNull<Control>("%HotkeyIcon"), 252, top + 72);
        }
        var action = cancel ? unready : confirm;
        var box = surface.PartyAction;
        if (sideParty && cancel) PaintPartyCancel(box);
        else if (players.Visible && !cancel) overlay.Embark(box, actionState, action.IsEnabled, zh, true);
        else overlay.DrawAction(box, cancel ? ButtonRole.Unready : ButtonRole.Select, actionState, action.IsEnabled, zh, true);
        if (action.IsEnabled) overlay.KeyHint(action.GetNodeOrNull<Control>("%HotkeyIcon"), width - 405, top + 72);
    }

    private void PaintPartyWaiting()
    {
        var panel = surface.WaitingPanel;
        overlay.DrawRect(panel, Bar);
        float x = panel.Position.X + 24, y = panel.GetCenter().Y;
        for (int i = 0; i < 3; i++, x += 10)
            overlay.DrawLine(new(x, y + 10), new(x + 10, y - 10), Yellow, 5, true);
        overlay.Text(waitingText, panel.Position.X + 78, y, panel.Size.X - 96, 21, theme.Bold, Paper);
    }

    private void PaintPartyCancel(Rect2 box)
    {
        var ink = unready.IsEnabled ? Ink : Muted;
        overlay.Cut(box, unready.IsEnabled ? Raised : Recess, 18);
        if (unready.IsEnabled && actionState.Sweep > 0)
            overlay.DrawRect(new(box.Position, new(7, box.Size.Y * actionState.Sweep)), Yellow);
        float y = box.GetCenter().Y + (actionState.Pressed ? 3 : 0), x = box.Position.X + 35;
        if (zh) overlay.Text("UNREADY", x, y - 16, 158, 12, theme.Label, ink);
        overlay.Text(zh ? "取消准备" : "Unready", x, y + (zh ? 9 : 0), 158, 28, theme.Bold, ink);
        float center = box.End.X - 57;
        overlay.DrawLine(new(center - 15, y - 15), new(center + 15, y + 15), ink, 4, true);
        overlay.DrawLine(new(center - 15, y + 15), new(center + 15, y - 15), ink, 4, true);
    }
}
