using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Potions;
using MegaCrit.Sts2.Core.Nodes.Relics;
using static SpireSelect.UiTheme;

namespace SpireSelect.Modes;

internal sealed partial class PartyDetails
{
    private const HorizontalAlignment Right = HorizontalAlignment.Right;

    private void Draw()
    {
        if (stopped) return;
        try
        {
            canvas.DrawRect(new(Vector2.Zero, PartyLayout.Size), Sheet);
            DrawProfile();
            DrawSection(0, "遗物", "RELICS", buttons[0].Length);
            DrawSection(1, "药水", "POTIONS", buttons[1].Length);
            DrawSection(2, "牌组", "DECK", total);
            canvas.DrawRect(new(0, 698, 1512, 92), Bar);
            canvas.DrawAction(PartyLayout.Back, ButtonRole.Back, backState, back.IsEnabled, zh, true);
            canvas.KeyHint(back.GetNodeOrNull<Control>("%HotkeyIcon"), 207, 723);
            canvas.Text(zh ? "选择卡牌或遗物查看详情" : "Select a card or relic to inspect it", 891, 744, 582, 18, Shared.Body, Paper, Right);
        }
        catch (Exception e) { Fail(e); }
    }

    private void DrawProfile()
    {
        canvas.DrawRect(new(0, 0, 458, 698), Recess);
        var art = PartyLayout.Portrait;
        var texture = Shared.Tower.GetSize();
        var crop = art.Size / Math.Max(art.Size.X / texture.X, art.Size.Y / texture.Y);
        canvas.DrawTextureRectRegion(Shared.Tower, art, new((texture - crop) * .4f, crop), new Color(Ink, .22f));
        if (portrait.Empty && player.Character.IconTexture is { } icon)
            canvas.DrawTextureRect(icon, new(119, 125, 220, 220), false);
        canvas.DrawRect(new(44, 0, 32, 4), new Color("ff00f0"));
        canvas.DrawRect(new(76, 0, 32, 4), Yellow);
        canvas.DrawRect(new(108, 0, 32, 4), new Color("00ffa2"));
        canvas.DrawRect(new(0, 471, 458, 4), Ink);
        canvas.Text("// PARTY MEMBER", 42, 510, 370, 14, Shared.Label);
        canvas.Text(name, 42, 561, 374, 58, Shared.Bold);
        canvas.DrawLine(new(42, 603), new(416, 603), Rule);
        canvas.Text(character, 42, 643, 192, 23, Shared.Bold);
        var hp = player.Creature;
        if (heart != null) canvas.DrawTextureRect(heart, new(245, 629, 29, 29), false);
        string reading = hp.HpDisplay.ShowsNumbers() ? $"{hp.CurrentHp} / {hp.MaxHp}" : "∞";
        canvas.Text(reading, 280, 643, 136, 28, Shared.Number, Ink, Right);
    }

    private void DrawSection(int section, string title, string english, int count)
    {
        var grid = grids[section];
        var window = grid.Window;
        float y = window.Position.Y - 36;
        if (zh) canvas.Text(title, 510, y, 66, 25, Shared.Bold);
        canvas.Text(zh ? "// " + english : english, zh ? 575 : 510, y + (zh ? 4 : 0), 276,
            zh ? 14 : 23, Shared.Label, zh ? Muted : Ink);
        canvas.Text(count.ToString(), 1290, y, 170, 26, Shared.Number, Ink, Right);
        canvas.DrawRect(new(510, window.Position.Y - 14, 950, 2), Ink);
        int start = first[section] * grid.Columns;
        int end = Math.Min(start + grid.Columns * grid.VisibleRows, grid.Count);
        for (int i = start; i < end; i++)
        {
            var box = grid.Cell(i, first[section]);
            var b = buttons[section][i];
            bool active = hot == b;
            if (section == 2) HistoryView.PaintCard(canvas, cards[i], box, active, compact: true);
            else
            {
                if (active) canvas.Cut(box.Grow(3), Yellow, 6);
                var image = b is NRelicBasicHolder relic ? relic.Relic.Icon.Texture : ((NPotionHolder)b).Potion?.Image.Texture;
                if (image == null) continue;
                var size = image.GetSize() * (48f / Math.Max(1, Math.Max(image.GetWidth(), image.GetHeight())));
                canvas.DrawTextureRect(image, new(box.GetCenter() - size / 2, size), false);
            }
        }
        if (grid.Last == 0) return;
        canvas.DrawRect(new(1455, window.Position.Y, 5, window.Size.Y), Rule);
        canvas.DrawRect(new(1455, grid.ThumbY(first[section]), 5, grid.ThumbHeight), Ink);
    }
}
