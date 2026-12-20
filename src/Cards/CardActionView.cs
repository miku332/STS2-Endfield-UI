using System.Reflection;
using Godot;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using static SpireSelect.UiTheme;

namespace SpireSelect.Cards;

internal sealed partial class CardActionView(Control screen, NCardGrid grid, CardAction action, CardSelectorPrefs prefs,
    FieldInfo selection, PileType pile, string source, bool zh) : ActionOverlay(screen, zh)
{
    private readonly Control content = grid.GetNode<Control>("ScrollContainer");
    private readonly NScrollbar scroll = grid.GetNode<NScrollbar>("Scrollbar");
    private readonly RichTextLabel label = screen.GetNode<RichTextLabel>("%BottomLabel");
    private readonly List<Vector2> marks = [];
    private int total, selected;
    private string prompt = "";
    private string? lastLabel;
    private Color gridColor;
    private Control.MouseFilterEnum toggleFilter;
    protected override int Count => total;
    protected override bool ShowUpgrade => preview == null && base.ShowUpgrade;

    public void Mount(int count)
    {
        total = count;
        if (action is CardAction.Upgrade or CardAction.Transform)
        {
            upgrade = root.GetNode<NTickbox>("%Upgrades");
            toggleFilter = upgrade.MouseFilter;
            undo.Remember(upgrade, () => upgrade.MouseFilter = toggleFilter);
            Prepare(upgrade);
            var panel = root.GetNode<Control>("ViewUpgrades");
            undo.Fade(panel);
            Ignore(panel);
            Ignore(panel.GetNode<Control>("MarginContainer"));
        }
        PreparePreviews();
        var bottom = root.GetNode<Control>("BottomText");
        undo.Fade(bottom);
        Ignore(bottom);
        foreach (var child in bottom.FindChildren("*", "Control", true, false).OfType<Control>()) Ignore(child);
        gridColor = grid.Modulate;
        undo.Remember(grid, () => grid.Modulate = gridColor);
        PrepareGrid(grid, content, scroll);
        MountActions();
    }

    public void Refresh(int count)
    {
        total = count;
        Update();
    }

    protected override void Align(bool resized, ref HashCode hash)
    {
        if (!Browsing(ref hash)) return;
        if (lastLabel != label.Text)
        {
            prompt = label.GetParsedText().Replace('\n', ' ').Trim();
            lastLabel = label.Text;
        }
        hash.Add(prompt);
        // Combat pile changes replace the entire set, even when its size stays the same.
        var cards = (HashSet<CardModel>)selection.GetValue(root)!;
        selected = cards.Count;
        hash.Add(selected);
        preview = single is { Panel.Visible: true } ? single : multiple is { Panel.Visible: true } ? multiple : null;
        hash.Add(preview);
        if (upgrade != null) upgrade.MouseFilter = preview == null ? toggleFilter : Control.MouseFilterEnum.Ignore;
        var tint = preview == null ? gridColor : Colors.Transparent;
        if (grid.Modulate != tint) grid.Modulate = tint;
        if (preview != null)
        {
            AlignPreview(preview, cards, ref hash);
            return;
        }
        AlignGrid(grid, content, scroll, ref hash);
        marks.Clear();
        if (selected == 0) return;
        var inverse = canvas.GetGlobalTransform().AffineInverse();
        foreach (var holder in grid.CurrentlyDisplayedCardHolders)
        {
            if (holder.CardModel is not { } card || !cards.Contains(card) || !holder.IsVisibleInTree()) continue;
            var mark = inverse * (holder.GetGlobalTransform() * new Vector2(0, 197));
            if (mark.Y < 225 || mark.Y > layout.Footer - 20) continue;
            marks.Add(mark);
            hash.Add(mark);
        }
    }

    private (string Cn, string En) Title => action switch
    {
        CardAction.Upgrade => ("升级卡牌", "UPGRADE A CARD"),
        CardAction.Transform => ("变化卡牌", "TRANSFORM A CARD"),
        CardAction.Enchant => ("附魔卡牌", "ENCHANT A CARD"),
        CardAction.Remove => ("移除卡牌", "REMOVE A CARD"),
        CardAction.Combat when pile == PileType.Discard => ("从弃牌堆选牌", "DISCARD PILE"),
        CardAction.Combat when pile == PileType.Draw => ("从抽牌堆选牌", "DRAW PILE"),
        CardAction.Combat when pile == PileType.Exhaust => ("从消耗牌堆选牌", "EXHAUST PILE"),
        _ => ("选择卡牌", "SELECT CARDS")
    };

    protected override void Draw()
    {
        if (preview != null) { DrawPreview(preview); return; }
        bool combat = action == CardAction.Combat;
        bool centered = combat && layout.Rows == 1;
        Header(Title.Cn, Title.En, centered ? source : prompt);
        if (centered) canvas.Text(prompt, 110, Page.MidY - 300, layout.Page.Width - 220, 30, Shared.Bold, Paper, Center);
        foreach (var point in marks)
        {
            canvas.DrawRect(new(point - new Vector2(29,19), new(58,38)), Yellow);
            canvas.Check(point, Ink);
        }
        DrawScroll(content);
        if (action == CardAction.Enchant) EnchantmentNote();
        else if (prefs.MaxSelect > 1 || prefs.RequireManualConfirmation) Quantity();
        else if (combat) Note(T("选中后立即生效", "Select a card to apply immediately"));
        else if (action == CardAction.Upgrade) Note(T("选择卡牌以预览升级效果", "Choose a card to preview its upgrade"));
    }

    private void Quantity() => Note(T($"已选  {selected}  /  {prefs.MaxSelect}  张", $"Selected  {selected}  /  {prefs.MaxSelect}"));

    public override void Dispose()
    {
        CardActionPatch.Views.Remove(grid);
        base.Dispose();
    }
}
