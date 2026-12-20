using Godot;
using MegaCrit.Sts2.Core.Entities.UI;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Relics;
using MegaCrit.Sts2.Core.Nodes.Screens.RelicCollection;

namespace SpireSelect.Modes;

internal sealed class RelicCollectionView : CollectionView<NRelicCollectionEntry>
{
    public RelicCollectionView(NRelicCollection screen, bool zh) : base(screen, zh, new("遗物收集", "RELIC COLLECTION", "遗物", "RELIC", "relics", "COMPENDIUM_RELIC_COLLECTION"))
    {
        string[] names = ["Starter", "Common", "Uncommon", "Rare", "Shop", "Ancient", "Event"];
        sections = names.Select((name, i) => ReadSection(screen.GetNode<NRelicCollectionCategory>("%" + name), name, i)).ToArray();
        if (items.Count == 0 || !items.Select(t => t.Button.relic.Id).SequenceEqual(screen.Relics.Select(r => r.Id)))
            throw new InvalidOperationException("Unexpected relic collection layout");
    }

    private Section ReadSection(NRelicCollectionCategory category, string name, int index)
    {
        var header = category.GetNode<RichTextLabel>("HBoxContainer/Header").GetParsedText().Split(['：', ':'], 2);
        var groups = new List<Group>();
        // Starter upgrades and ancient donors are created at run time. Use the game's ordering.
        var children = category.GetChildren().OfType<NRelicCollectionCategory>().Where(c => !c.IsQueuedForDeletion()).ToArray();
        foreach (var child in children.Length == 0 ? [category] : children)
        {
            var grid = child.GetNode<GridContainer>("MarginContainer/RelicsContainer");
            grids.Add(grid);
            var icons = grid.GetChildren().OfType<NRelicCollectionEntry>().Where(e => !e.IsQueuedForDeletion())
                .Select(e => new Item(e, e.GetNode<Control>("RelicHolder"), index)).ToArray();
            if (icons.Length == 0) continue;
            items.AddRange(icons);
            var icon = child.GetNode<TextureRect>("HBoxContainer/Icon");
            string label = index == 5 ? child.GetNode<RichTextLabel>("HBoxContainer/Header").GetParsedText().TrimEnd('：', ':') : "";
            groups.Add(new(icons, label, icon.Visible ? icon.Texture : null));
        }
        if (index == 0 && groups.Count == 2 && groups.All(g => g.Items.Length == 6))
            groups = [new([.. groups[0].Items, .. groups[1].Items], "", null)];
        return new(name.ToUpperInvariant(), header[0].Trim(), header.Length == 2 ? header[1].Trim() : "", groups.ToArray());
    }

    protected override void HideHeaders()
    {
        var list = content.GetNode<VBoxContainer>("Relics");
        Ignore(list);
        foreach (var category in list.FindChildren("*", "VBoxContainer", true, false).OfType<NRelicCollectionCategory>())
        {
            var header = category.GetNode<Control>("HBoxContainer");
            restore.Fade(header);
            Ignore(header);
            Ignore(header.GetNode<Control>("Icon"));
            Ignore(category.GetNode<Control>("Spacer"));
        }
    }

    protected override float ArrangeSection(Section s, float y, List<Item[]> rows)
    {
        var page = Page;
        y += 56;
        foreach (var g in s.Groups)
        {
            g.Top = y;
            if (g.Name.Length > 0) y += 54;
            bool paired = ReferenceEquals(s, sections[0]) && g.Items.Length == 12;
            if (paired) g.Divider = new(page.Left + 607, y + 5, 1, 82);
            for (int j = 0; j < g.Items.Length; j++)
                g.Items[j].Box = page.Tile(j, y, paired);
            rows.AddRange(g.Items.Chunk(page.Columns));
            y += page.GridHeight(g.Items.Length) + 26;
        }
        y += 20;
        return y;
    }

    protected override void AlignIcon(Item item, float scale) => item.Holder.Scale = Vector2.One * (1.12f * scale);

    protected override void ReadDetail(Item item)
    {
        var entry = item.Button;
        if (entry.ModelVisibility != ModelVisibility.Visible)
        {
            var icon = item.Holder.GetChild(0) switch { TextureRect t => t.Texture, NRelic r => r.Icon.Texture, _ => null };
            ShowPlaceholder(entry.ModelVisibility, icon);
            return;
        }
        var relic = entry.relic;
        var character = ModelDb.AllCharacters.FirstOrDefault(c => c.RelicPool.AllRelicIds.Contains(relic.Id));
        // The second half of the starter row follows the original starters in the same order.
        if (character == null && item.Category == 0 && sections[0].Groups[0].Items is { Length: 12 } starters
            && Array.IndexOf(starters, item) is int index && index >= 6)
            character = ModelDb.AllCharacters.FirstOrDefault(c => c.StartingRelics.Any(r => r.Id == starters[index - 6].Button.relic.Id));
        ShowEffect(relic.Title, relic.DynamicDescription, relic.BigIcon ?? relic.Icon, character);
    }
}
