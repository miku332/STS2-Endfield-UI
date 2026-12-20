using Godot;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Nodes.Screens.ModdingScreen;
using static SpireSelect.UiTheme;

namespace SpireSelect.Settings;

internal sealed partial class ModdingView
{
    private void Paint()
    {
        var c = canvas;
        float left = layout.Left, bottom = layout.Page.BarTop;
        c.DrawRect(new Rect2(-left, 0, layout.Page.Width, layout.Page.Height).Grow(32), Sheet);
        c.DrawRect(new(-left - 32, -32, left + 834, bottom + 32), Recess);
        c.DrawLine(new(802, 0), new(802, bottom), Rule);
        c.DrawRect(new(82, 69, 44, 6), Ink);
        c.Text(zh ? "MOD SETTINGS" : "SETTINGS", 142, 72, 500, 16, Shared.Label);
        c.Text(zh ? "模组设置" : "MOD SETTINGS", 80, 132, 658, 68, zh ? Shared.Bold : Shared.Label);
        c.Text(zh ? "已下载的模组" : "Installed mods", 80, 224, zh ? 150 : 194, 23, Shared.Bold);
        c.Text(rows.Length.ToString(), zh ? 240 : 288, 224, 120, 23, Shared.Number);
        c.Text(zh ? "启用" : "Enabled", 648, 224, 92, 18, Shared.Bold, Ink, HorizontalAlignment.Center);
        c.DrawRect(new(80, 251, 658, 3), Ink);
        if (scroll.Scrollbar.Visible)
            c.ScrollTrack(layout.Track, (float)scroll.Scrollbar.Ratio, SettingsLayout.Thumb(list.Size.Y, content.Size.Y));
        if (layout.ShowArt(details.Height))
        {
            c.DrawSetTransform(new(1952, bottom - 334), 0, new(-1, 1));
            c.DrawTextureRect(Shared.Tower, new(0, 0, 1150, 767), false, new Color(Ink, .48f));
            c.DrawSetTransform(Vector2.Zero);
            foreach (float y in new[] { bottom - 223, bottom - 68 })
            {
                c.DrawLine(new(802, y), new(1920 + left, y), new Color(Ink, .14f));
                foreach (int x in new[] { 894, 1828 })
                {
                    c.DrawLine(new(x - 8, y), new(x + 8, y), Muted);
                    c.DrawLine(new(x, y - 8), new(x, y + 8), Muted);
                }
            }
        }
        if (selected == null)
            c.Text(rows.Length == 0 ? zh ? "暂无模组" : "No mods installed" : zh ? "选择模组查看详情" : "Select a mod to view details",
                894, 124, 920, 34, Shared.Bold, Muted);
        c.DrawRect(new(-left - 32, bottom, layout.Page.Width + 64, 136), Bar);
        c.DrawAction(layout.Back, ButtonRole.Back, backState, back.IsEnabled, zh, true);
        c.KeyHint(back.GetNodeOrNull<Control>("%HotkeyIcon"), 262, bottom + 31);
        if (warning.Visible)
        {
            for (int i = 0; i < 6; i++)
            {
                int x = (zh ? 922 : 776) + i * 6;
                c.DrawLine(new(x, bottom + 62), new(x + 12, bottom + 42), Yellow, 2, true);
            }
            c.Text(zh ? "启用或停用模组后，需重启游戏才能生效" : "Restart the game to apply your mod changes.",
                zh ? 986 : 840, bottom + 52, zh ? 414 : 550, 21, Shared.Body, Paper);
        }
        Button(c, create, layout.Create, zh ? "制作模组" : "Make Mods", false);
        Button(c, get, layout.Get, zh ? "获取模组" : "Get Mods", true);
    }

    private static void Button(Control c, NModMenuButton button, Rect2 box, string title, bool light)
    {
        bool hot = ButtonPatch.Focused(button);
        c.Cut(box, hot ? Yellow : light ? Raised : KeyFill, 15);
        c.Text(title, box.Position.X, box.GetCenter().Y + (ButtonPatch.Pressed(button) ? 3 : 0), box.Size.X,
            25, Shared.Bold, hot || light ? Ink : Paper, HorizontalAlignment.Center);
    }

    private void PaintRows()
    {
        if (dirty) return;
        foreach (var row in rows)
        {
            var box = SettingsLayout.RowBounds(row.Node.GetRect(), content.Position);
            if (!row.Node.Visible || !SettingsLayout.InView(box, list.Size.Y)) continue;
            bool current = selected == row.Node;
            bool focused = row.Highlight.Modulate.A > 0 || ButtonPatch.Focused(row.Tick);
            if (current) list.Cut(box, Yellow, 15);
            else if (focused) list.DrawRect(box, Raised);
            if (!current) list.DrawLine(new(0, box.End.Y + 2), new(box.End.X, box.End.Y + 2), Rule);
            var color = current || row.Tick.IsTicked ? Ink : Muted;
            float y = box.GetCenter().Y;
            bool failed = row.Node.Mod?.state == ModLoadState.Failed;
            float end = box.End.X - 148;
            if (row.Hint.Visible)
            {
                end -= 58;
                list.KeyHint(row.Hint, end, y - 21);
            }
            if (failed)
            {
                end -= 40;
                list.DrawRect(new(end, y - 15, 30, 30), Ink);
                list.Text("!", end, y, 30, 22, Shared.Bold, Yellow, HorizontalAlignment.Center);
            }
            list.Text(row.Title, 22, y, end - 30, 26, current ? Shared.Bold : Shared.Body, color);
            if (row.Icon.Texture is { } icon)
            {
                var scale = 30f / Math.Max(1, Math.Max(icon.GetWidth(), icon.GetHeight()));
                var iconSize = icon.GetSize() * scale;
                list.DrawTextureRect(icon, new(new Vector2(box.End.X - 110, y) - iconSize / 2, iconSize), false,
                    current ? Ink : Muted);
            }
            var center = box.Position + row.Tick.GetRect().GetCenter();
            var tick = new Rect2(center - new Vector2(15, 15), new(30, 30));
            if (ButtonPatch.Focused(row.Tick)) list.DrawRect(tick.Grow(5), Ink, false, 2);
            if (row.Tick.IsTicked)
            {
                list.DrawRect(tick, color);
                list.Check(center, Paper);
            }
            else list.DrawRect(tick, color, false, 2);
        }
    }
}
