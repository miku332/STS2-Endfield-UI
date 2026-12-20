using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.UI;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Potions;
using MegaCrit.Sts2.Core.Nodes.Screens.PotionLab;

namespace SpireSelect.Modes;

internal sealed class PotionLabView : CollectionView<NLabPotionHolder>
{
    private sealed record Bottle(NPotion Icon, ModelVisibility Visibility, CharacterModel? Character);
    private readonly Dictionary<NLabPotionHolder, Bottle> bottles = new();
    private readonly List<Control> headers = new();
    protected override float Inset => PotionLabLayout.Inset;
    protected override bool HoverOnly => true;

    public PotionLabView(NPotionLab screen, bool zh) : base(screen, zh,
        new("药水研究所", "POTION LAB", "药水", "POTION", "potions", "POTION_LAB_COLLECTION"))
    {
        var visibility = AccessTools.Field(typeof(NLabPotionHolder), "_visibility");
        if (visibility?.FieldType != typeof(ModelVisibility)) throw new MissingFieldException("Potion visibility");
        string[] names = ["Common", "Uncommon", "Rare", "Special"];
        sections = names.Select((name, index) =>
        {
            var category = screen.GetNode<NPotionLabCategory>("%" + name);
            var header = category.GetNode<RichTextLabel>("Header");
            headers.Add(header);
            var text = header.GetParsedText().Split(['：', ':'], 2);
            var grid = category.GetNode<GridContainer>("MarginContainer/PotionsContainer");
            grids.Add(grid);
            var entries = new List<Item>();
            foreach (var child in grid.GetChildren().Where(c => !c.IsQueuedForDeletion()))
            {
                if (child is not NLabPotionHolder button || visibility.GetValue(button) is not ModelVisibility state)
                    throw new InvalidOperationException("Unexpected potion entry");
                var holder = button.GetNode<Control>("PotionHolder");
                var icon = holder.GetChildren().OfType<NPotion>().Single();
                var owner = ModelDb.AllCharacters.FirstOrDefault(c => c.PotionPool.AllPotionIds.Contains(icon.Model.Id));
                bottles.Add(button, new(icon, state, owner));
                entries.Add(new(button, holder, index));
            }
            // Keep native order within each pool. Event and token potions share the special section.
            var ordered = entries.OrderBy(e => bottles[e.Button].Character != null).ToArray();
            items.AddRange(ordered);
            return new Section(name.ToUpperInvariant(), text[0].Trim(), text.Length > 1 ? text[1].Trim() : "",
                [new Group(ordered, "", null)]);
        }).ToArray();
        if (items.Count == 0) throw new InvalidOperationException("No lab potions");
    }

    protected override void HideHeaders()
    {
        foreach (var header in headers) restore.Fade(header);
        foreach (var item in items)
        {
            var holder = item.Holder;
            var icon = bottles[item.Button].Icon;
            var position = icon.Position;
            restore.Remember(icon, () => icon.Position = position);
            var pivot = holder.PivotOffset;
            restore.Remember(holder, () => holder.PivotOffset = pivot);
            foreach (var texture in holder.FindChildren("*", "TextureRect", true, false).OfType<Control>()) Ignore(texture);
        }
    }

    protected override float ArrangeSection(Section section, float y, List<Item[]> rows)
    {
        var group = section.Groups[0];
        int shared = group.Items.Count(t => bottles[t.Button].Character == null);
        var grid = new PotionLabLayout(Page, shared, group.Items.Length - shared);
        group.Divider = grid.Divider(y);
        for (int i = 0; i < group.Items.Length; i++) group.Items[i].Box = grid.Tile(i, y);
        rows.AddRange(group.Items.GroupBy(t => t.Box.Position.Y).OrderBy(row => row.Key)
            .Select(row => row.OrderBy(t => t.Box.Position.X).ToArray()));
        return y + grid.SectionHeight;
    }

    protected override float JumpTo(Section section, float total) =>
        PotionLabLayout.Jump(Page, section.Top, sections.Last(s => s.Count > 0).Top, total);

    protected override int VerticalNeighbor(Item current, Item[] row, int fallback) =>
        PotionLabLayout.Nearest(current.Box.GetCenter().X, row.Select(t => t.Box.GetCenter().X).ToArray());

    protected override void AlignIcon(Item item, float scale)
    {
        // PotionHolder fills the entry. NPotion remains centered and owns the native hover tween.
        var icon = bottles[item.Button].Icon;
        var center = item.Box.Size * scale / 2;
        icon.Position = center - icon.Size / 2;
        item.Holder.PivotOffset = center;
        item.Holder.Scale = Vector2.One * (70f / 60 * scale);
    }

    protected override void ReadDetail(Item item)
    {
        var bottle = bottles[item.Button];
        if (bottle.Visibility != ModelVisibility.Visible)
        {
            ShowPlaceholder(bottle.Visibility, bottle.Icon.Image.Texture);
            return;
        }
        var model = bottle.Icon.Model;
        ShowEffect(model.Title, model.DynamicDescription, model.LargeImage ?? model.Image, bottle.Character);
    }
}
