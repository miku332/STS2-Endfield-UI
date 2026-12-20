using Godot;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using static SpireSelect.UiTheme;
using static SpireSelect.Maps.MapHistoryLayout;

namespace SpireSelect.Maps;

internal sealed class MapHistoryView
{
    private const float Pad = 27;
    private static readonly Color Line = new("494948"), Soft = new("c8c8c5");
    private readonly Control panel;
    private readonly string floor, room, player;
    private readonly (string Hp, string Max, string Gold) stats;
    private readonly Texture2D? heart, coin;
    private readonly float width, divider;
    private readonly List<(string Title, float X, Color Color)> headings = [];

    public MapHistoryView(Control panel, NMapPointHistoryHoverTip tip)
    {
        this.panel = panel;
        floor = tip.GetNode<Label>("%Title").Text.Trim();
        room = tip.GetNode<RichTextLabel>("%RoomStats").GetParsedText().Trim();
        player = tip.GetNode<RichTextLabel>("%PlayerStats").GetParsedText().Trim();
        if (floor.Length == 0 || room.Length == 0 || player.Length == 0)
            throw new InvalidOperationException("Incomplete map history header");
        stats = Stats(player);
        const string atlas = "res://images/atlases/ui_atlas.sprites/top_bar/";
        if (stats.Hp.Length > 0) heart = ResourceLoader.Load<Texture2D>(atlas + "top_bar_heart.tres");
        if (stats.Gold.Length > 0) coin = ResourceLoader.Load<Texture2D>(atlas + "top_bar_gold.tres");

        var actions = tip.GetNode<RichTextLabel>("%CardStats");
        var rows = Actions(actions.Text);
        var rewards = ReadGroup(tip, "Reward");
        var skipped = ReadGroup(tip, "Skipped");
        int longest = Math.Max(rewards.Rows.Length, skipped.Rows.Length);
        width = longest > 5 || rows.Length > 4 || Shared.Bold.GetStringSize(room, fontSize: 22).X > 240 ? 560 : 460;
        float inner = width - 2 * Pad;
        float y = 140;
        if (rows.Length > 0)
        {
            // Short combat stats share a line. Events, purchases and longer translations wrap naturally.
            string summary = string.Join("     ", rows);
            bool compact = rows.Length <= 3 && !summary.Contains("[img") &&
                Shared.Body.GetStringSize(string.Join("     ", Lines(actions.GetParsedText())), fontSize: 20).X < inner - 5;
            y += AddText(actions, compact ? summary : string.Join('\n', rows), Pad, y, inner, Paper, 20, 3) + 15;
        }
        divider = y;
        var groups = new[] { rewards, skipped }.Where(g => g.Rows.Length > 0).ToArray();
        if (groups.Length > 0)
        {
            float top = divider + 53;
            bool pair = groups.Length == 2;
            for (int i = 0; i < groups.Length; i++)
            {
                var group = groups[i];
                float x = i == 0 ? Pad : width / 2 + Pad;
                var color = group == skipped ? Soft : Paper;
                headings.Add((group.Title, x, color));
                // A single long list can use both columns. Never drop the native second column.
                bool split = !pair && group.Rows.Length > 5;
                float column = pair || split ? inner / 2 - 15 : inner;
                int count = split ? (group.Rows.Length + 1) / 2 : group.Rows.Length;
                for (int j = 0; j < group.Rows.Length; j += count)
                {
                    var text = string.Join('\n', group.Rows.Skip(j).Take(count));
                    float h = AddText(group.Source, text, x, top, column, color, longest > 7 ? 18 : 21, longest > 7 ? 3 : 7);
                    y = Math.Max(y, top + h);
                    x = width / 2 + Pad;
                }
            }
            y += 23;
        }
        panel.Size = new(width, y);
    }

    private static (string Title, RichTextLabel Source, string[] Rows) ReadGroup(NMapPointHistoryHoverTip tip, string key)
    {
        var group = tip.GetNode<Control>($"%{key}Stats");
        var header = group.GetNode<Label>("Header").Text.TrimEnd('：', ':');
        var columns = tip.GetNode<Control>($"%{key}Rows").GetChildren().OfType<RichTextLabel>().ToArray();
        var rows = columns.Where(c => group.Visible && c.Visible).SelectMany(c => Lines(c.Text)).ToArray();
        return (header, columns.First(), rows);
    }

    private float AddText(RichTextLabel source, string text, float x, float y, float w, Color tint, int size, int gap)
    {
        var label = new RichTextLabel
        {
            MouseFilter = Control.MouseFilterEnum.Ignore, ScrollActive = false, BbcodeEnabled = true,
            AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomEffects = source.CustomEffects,
            Position = new(x, y), Size = new(w, 1)
        };
        panel.AddChild(label);
        label.AddThemeFontOverride("normal_font", Shared.Body);
        label.AddThemeFontOverride("bold_font", Shared.Bold);
        label.AddThemeFontSizeOverride("normal_font_size", size);
        label.AddThemeFontSizeOverride("bold_font_size", size);
        label.AddThemeColorOverride("default_color", tint);
        label.AddThemeConstantOverride("line_separation", gap);
        label.Text = text.Replace("[/img]", "[/img] ").Replace("[red]", "[color=#ff918a]").Replace("[/red]", "[/color]")
            .Replace("[green]", "[color=#95dfa1]").Replace("[/green]", "[/color]");
        int h = label.GetContentHeight();
        if (h <= 0) throw new InvalidOperationException("Empty map history row");
        label.Size = new(w, h + 3);
        return label.Size.Y;
    }

    public void Draw()
    {
        var c = panel;
        c.DrawRect(new(Vector2.Zero, c.Size), Bar);
        c.DrawRect(new(Pad, 30, 6, 30), Yellow);
        c.Text(floor, Pad + 18, 45, 132, 32, Shared.Bold, Paper);
        var (kind, name) = Room(room);
        float nameWidth = Shared.Bold.GetStringSize(name, fontSize: 23).X + 2;
        float kindWidth = Shared.Bold.GetStringSize(kind, fontSize: 19).X + 2;
        float separator = width - Pad - nameWidth - 12;
        if (kind.Length > 0 && separator - kindWidth - 12 >= 187)
        {
            c.Text(kind, separator - kindWidth - 12, 45, kindWidth, 19, Shared.Bold, Soft);
            c.DrawLine(new(separator, 33), new(separator, 57), Line);
            c.Text(name, separator + 12, 45, nameWidth, 23, Shared.Bold, Paper);
        }
        else c.Text(room, 187, 45, width - 187 - Pad, 23, Shared.Bold, Paper, HorizontalAlignment.Right);
        c.DrawLine(new(Pad, 84), new(width - Pad, 84), Line);
        if (heart == null || (stats.Gold.Length > 0 && coin == null))
            c.Text(player, Pad, 112, width - 2 * Pad, 24, Shared.Bold, Paper);
        else
        {
            c.DrawTextureRect(heart, new(Pad, 96, 34, 34), false);
            float x = Pad + 44;
            float valueWidth = Math.Min(91, Shared.Number.GetStringSize(stats.Hp, fontSize: 32).X + 3);
            c.Text(stats.Hp, x, 113, valueWidth, 32, Shared.Number, new Color("ff847c"));
            x += valueWidth;
            string max = "/ " + stats.Max;
            float maxWidth = Math.Min(85, Shared.Number.GetStringSize(max, fontSize: 24).X + 3);
            c.Text(max, x, 116, maxWidth, 24, Shared.Number, Paper);
            if (coin != null)
            {
                x += maxWidth + 30;
                c.DrawTextureRect(coin, new(x, 96, 34, 34), false);
                c.Text(stats.Gold, x + 44, 113, width - Pad - x - 44, 32, Shared.Number, new Color("f8ca68"));
            }
        }
        if (headings.Count == 0) return;
        c.DrawLine(new(Pad, divider), new(width - Pad, divider), Line);
        if (headings.Count == 2) c.DrawLine(new(width / 2, divider + 17), new(width / 2, c.Size.Y - 23), Line);
        foreach (var (title, x, color) in headings) c.Text(title, x, divider + 31, 174, 23, Shared.Bold, color);
    }
}
