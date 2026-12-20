using Godot;
using static SpireSelect.UiTheme;

namespace SpireSelect.Settings;

internal sealed partial class SettingsView
{
    private static readonly string[] Categories = ["GAMEPLAY", "GRAPHICS", "AUDIO", "INPUT"];

    private static string Category(int i) => i < Categories.Length ? Categories[i] : "MOD";

    private void Paint(Control c)
    {
        var page = layout.Page;
        float x = layout.Left;
        c.DrawRect(new Rect2(0, 0, page.Width, page.Height).Grow(32 / page.Scale), Sheet);
        c.DrawRect(new(-32, -32, x + 576, page.BarTop + 32), Recess);
        c.DrawRect(new(x + 543, 0, 1, page.BarTop), Rule);
        c.DrawSetTransform(new(x, 0));
        c.DrawRect(new(82, 0, 32, 4), new Color("ff00f0"));
        c.DrawRect(new(114, 0, 32, 4), Yellow);
        c.DrawRect(new(146, 0, 32, 4), new Color("00ffa2"));
        c.DrawColoredPolygon([new(82,89),new(102,53),new(110,53),new(90,89)], Ink);
        c.DrawColoredPolygon([new(96,89),new(111,62),new(115,69),new(104,89)], Ink);
        c.DrawColoredPolygon([new(110,89),new(118,75),new(126,89)], Ink);
        if (zh) c.Text("// SETTINGS", 144, 53, 126, 13, Shared.Label);
        c.Text(zh ? "设置" : "SETTINGS", 144, zh ? 78 : 68, 130, 27, Shared.Bold);
        c.DrawLine(new(278, 69), new(474, 69), Rule);
        for (int i = 0; i < 9; i++) c.DrawLine(new(420 + i * 6, 74), new(426 + i * 6, 65), Ink, 2, true);
        float line = layout.ArtTop(tabs.Length) - 1;
        c.DrawLine(new(86, line), new(470, line), Rule);
        c.DrawSetTransform(Vector2.Zero);
        if (active < 0) return;
        for (int i = 0; i < tabs.Length; i++)
        {
            var box = layout.Tab(i, tabs.Length);
            float y = box.GetCenter().Y;
            if (active == i) c.Cut(box, Yellow, 14);
            else if (box.HasPoint(mouse)) c.Cut(box, Raised, 14);
            else if (i > 0 && active != i - 1) c.DrawRect(new(x + 86, box.Position.Y, 384, 1), Rule);
            if (zh) c.Text(Category(i), x + 166, y - 17, 230, 13, Shared.Label, active == i ? Ink : Muted);
            c.Text(titles[i], x + 166, zh ? y + 9 : y, 245, 30, Shared.Bold);
            if (i < stock.Length) TabIcon(c, new(x + 115, y), i);
            if (active != i) continue;
            c.DrawLine(new(x + 426, y), new(x + 454, y), Ink, 3);
            c.DrawPolyline([new(x + 443, y - 11), new(x + 454, y), new(x + 443, y + 11)], Ink, 3, true);
        }
        c.KeyHint(manager.GetNodeOrNull<Control>("LeftTabIcon"), x + 75, 115);
        c.KeyHint(manager.GetNodeOrNull<Control>("RightTabIcon"), x + 422, 115);
        c.DrawRect(new(x + 647, 83, 46, 6), Ink);
        c.Text(zh ? Category(active) : "SETTINGS", x + 710, 86, 540, 20, Shared.Label);
        c.Text(titles[active], x + 644, 148, 884, 78, Shared.Bold);
        c.Text($"{active + 1:00}", x + 1618, 160, 105, 59, Shared.Number, Ink, HorizontalAlignment.Right);
        c.Text("/", x + 1735, 171, 25, 29, Shared.Body, Muted);
        c.Text($"{tabs.Length:00}", x + 1762, 172, 43, 25, Shared.Number);
        c.DrawRect(new(x + 644, 225, 1152, 3), Ink);
        if (scroll.Scrollbar.Visible)
            c.ScrollTrack(layout.Scrollbar, (float)scroll.Scrollbar.Ratio,
                SettingsLayout.Thumb(clip.Size.Y, panels[active].Size.Y + SettingsLayout.BottomPadding));
        if (active >= 3) c.DrawRect(layout.List, Bar);
        Footer(c);
    }

    private static void TabIcon(Control c, Vector2 p, int i)
    {
        c.DrawSetTransform(p);
        if (i == 0)
        {
            for (int k = -1; k <= 1; k++)
            {
                int x = k == 0 ? 7 : k * 2 - 7;
                c.DrawLine(new(-19, k * 11), new(19, k * 11), Ink, 3);
                c.DrawRect(new(x - 4, k * 11 - 4, 8, 8), Recess);
                c.DrawRect(new(x - 4, k * 11 - 4, 8, 8), Ink, false, 2);
            }
        }
        else if (i == 1)
        {
            c.DrawRect(new(-18,-16,36,26), Ink, false, 3);
            c.DrawLine(new(-14,4), new(14,4), Ink, 2);
            c.DrawLine(new(0,10), new(0,16), Ink, 3);
            c.DrawLine(new(-10,16), new(10,16), Ink, 3);
        }
        else if (i == 2)
        {
            int[] heights = [5, 12, 19, 11, 6];
            for (int k = 0; k < 5; k++) c.DrawRect(new(k * 9 - 19, -heights[k], 3, heights[k] * 2), Ink);
        }
        else
        {
            c.DrawRect(new(-18,-12,36,24), Ink, false, 3);
            for (int k = 0; k < 8; k++) c.DrawRect(new(-12 + k % 4 * 7, -7 + k / 4 * 5, 3, 3), Ink);
            c.DrawRect(new(-8,5,16,3), Ink);
        }
        c.DrawSetTransform(Vector2.Zero);
    }

    private void PaintArt(Control c)
    {
        float y = c.Size.Y - 376;
        c.DrawTextureRect(Shared.Tower, new(-77, y + 21, 1164, 776), false, new Color(Ink, .72f));
        c.Route([new(247,y+300), new(247,y+236), new(298,y+157), new(402,y+54), new(402,y+8)], .82f, [0,2,3]);
        c.Flock([(268,(int)y+69,.7f,4), (300,(int)y+70,1.1f,-5), (353,(int)y+25,.78f,4)]);
    }

    private void Footer(Control c)
    {
        float x = layout.Left, y = layout.Page.BarTop + 52;
        c.DrawRect(new(-32, y - 52, layout.Page.Width + 64, 136), Bar);
        if (!inRun && back.IsEnabled)
        {
            c.DrawAction(layout.Back, ButtonRole.Back, backState, true, zh, true);
            c.DrawSetTransform(Vector2.Zero);
            c.KeyHint(back.GetNodeOrNull<Control>("%HotkeyIcon"), x + 262, y - 21);
        }
        c.DrawPolyline([new(x+827,y-5),new(x+834,y-5),new(x+842,y-12),new(x+842,y+12),
            new(x+834,y+5),new(x+827,y+5),new(x+827,y-5)], Paper, 2, true);
        foreach (int radius in new[] { 10, 16 }) c.DrawArc(new(x+842,y), radius, -.85f, .85f, 12, Paper, 2, true);
        if (zh) c.Text("MASTER VOLUME", x + 884, y - 14, 172, 13, Shared.Label, Paper);
        c.Text(zh ? "全局音量" : "Master Volume", x + 884, zh ? y + 8 : y, 159, 23, Shared.Bold, Paper);
        c.Slider(layout.Volume, (float)master.Ratio, true, dragging || layout.Volume.HasPoint(mouse));
        c.Text($"{master.Value:0}%", x + 1420, y, 103, 29, Shared.Number, Paper);
        if (!reset.Visible) return;
        c.DrawRect(new(x + 1551, y - 22, 1, 44), Muted);
        bool hot = layout.Reset.HasPoint(mouse);
        c.Cut(layout.Reset, hot ? Yellow : KeyFill, 12);
        var color = hot ? Ink : Paper;
        c.DrawArc(new(x + 1643,y), 12, -2.6f, 2.5f, 28, color, 3, true);
        c.DrawPolyline([new(x+1631,y-14),new(x+1631,y-4),new(x+1641,y-4)],color,3);
        if (zh) c.Text("RESET", x + 1678, y - 14, 118, 13, Shared.Label, color);
        c.Text(zh ? "重置为默认" : "Reset Defaults", x + 1678, zh ? y + 8 : y, 147, 24, Shared.Bold, color);
    }
}
