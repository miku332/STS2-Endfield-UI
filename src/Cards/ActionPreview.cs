using Godot;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using static SpireSelect.UiTheme;

namespace SpireSelect.Cards;

internal sealed partial class CardActionView
{
    private sealed record Preview(Control Panel, Control Cards, Control? Result);
    private Preview? single, multiple, preview;
    private Label? enchantTitle;
    private RichTextLabel? enchantText;
    private TextureRect? enchantIcon;
    private int deckSize;
    private string removedTitle = "";
    private bool random;

    private void PreparePreviews()
    {
        switch (action)
        {
            case CardAction.Combat: return;
            case CardAction.Select:
            case CardAction.Remove:
                multiple = BindPreview("PreviewContainer");
                break;
            case CardAction.Transform:
                single = BindPreview("PreviewContainer", "TransformPreview");
                break;
            case CardAction.Upgrade:
                single = BindPreview("UpgradeSinglePreviewContainer", "UpgradePreview");
                multiple = BindPreview("UpgradeMultiPreviewContainer");
                break;
            case CardAction.Enchant:
                single = BindPreview("EnchantSinglePreviewContainer", "EnchantPreview");
                multiple = BindPreview("EnchantMultiPreviewContainer");
                enchantTitle = root.GetNode<Label>("%EnchantmentTitle");
                enchantText = root.GetNode<RichTextLabel>("%EnchantmentDescription");
                enchantIcon = root.GetNode<TextureRect>("%EnchantmentIcon");
                undo.Fade(root.GetNode<Control>("EnchantmentDescriptionContainer"));
                break;
        }
    }

    private Preview BindPreview(string name, string? pair = null)
    {
        var panel = root.GetNode<Control>(name);
        if (action == CardAction.Remove)
            ButtonPatch.MarkRemoval(panel.GetNode<NButton>("PreviewConfirm"), () => selected > 0, undo);
        undo.Fade(panel.GetNode<Control>("Background"));
        if (pair == null) return new(panel, panel.GetNode<Control>("Cards"), null);
        var comparison = panel.GetNode<Control>(pair);
        undo.Fade(comparison.GetNode<Control>("Arrows"));
        return new(panel, comparison.GetNode<Control>("Before"), comparison.GetNode<Control>("After"));
    }

    private void AlignPreview(Preview current, HashSet<CardModel> cards, ref HashCode hash)
    {
        random = false;
        if (current.Result != null)
        {
            AlignHolders(current.Cards, false);
            AlignHolders(current.Result, true);
            hash.Add(random);
        }
        else
        {
            AlignHolders(current.Cards, null);
            if (action != CardAction.Remove || selected != 1) return;
            var card = cards.First();
            removedTitle = card.Title;
            deckSize = card.Owner.Deck.Cards.Count;
            hash.Add(removedTitle);
            hash.Add(deckSize);
        }
    }

    // Use only live holders. The game can leave old children queued for deletion on re-entry.
    private void AlignHolders(Control parent, bool? after)
    {
        int index = 0;
        for (int i = 0; i < parent.GetChildCount(); i++)
        {
            if (parent.GetChild(i) is not NPreviewCardHolder holder || holder.IsQueuedForDeletion()) continue;
            if (after is bool right)
            {
                Place(holder, Page.Pair(right, index, selected), Page.PairScale(selected));
                // The game disables the result hitbox only for cycling transformations.
                if (right && action == CardAction.Transform && holder.Hitbox.MouseFilter == Control.MouseFilterEnum.Ignore)
                    random = true;
            }
            else if (action == CardAction.Remove && selected == 1) Place(holder, Page.Removed, 1.42f);
            else Place(holder, Page.Row(index, selected), Page.RowScale(selected));
            index++;
        }
    }

    private void DrawPreview(Preview current)
    {
        bool removal = action == CardAction.Remove && selected > 0;
        var (cn, en) = action switch
        {
            CardAction.Upgrade => ("确认升级", "UPGRADE PREVIEW"),
            CardAction.Transform => ("确认变化", "TRANSFORM A CARD"),
            CardAction.Enchant => ("确认附魔", "ENCHANT A CARD"),
            CardAction.Remove when removal => ("确认移除", "REMOVE A CARD"),
            _ => ("确认选择", "CONFIRM SELECTION")
        };
        Header(cn, en, random ? T("随机变化", "Random transformation") : source.Length > 0 ? source : prompt);
        if (current.Result != null && selected > 0)
        {
            var (before, after) = action switch
            {
                CardAction.Upgrade => (T("升级前", "Before"), T("升级后", "Upgraded")),
                CardAction.Enchant => (T("附魔前", "Before"), T("附魔后", "Enchanted")),
                _ => (T("变化前", "Before"), random ? T("可能的结果", "Possible outcome") : T("变化后", "Transformed"))
            };
            var left = Page.Pair(false, 0, selected);
            var right = Page.Pair(true, selected - 1, selected);
            float y = left.Y - 211 * Page.PairScale(selected) - 39;
            float half = (right.X - left.X) / 2 - (selected - 1) * Page.PairScale(selected) * 166;
            canvas.Text(before, layout.Mid - half - 200, y, 400, 26, Shared.Bold, Paper, Center);
            canvas.Text(after, layout.Mid + half - 200, y, 400, 26, Shared.Bold, Paper, Center);
            ComparisonArrow(new(layout.Mid, left.Y));
        }
        if (removal && selected == 1) DrawRemoval();
        if (action == CardAction.Enchant) EnchantmentNote();
        else if (random) Note(T("轮播卡牌仅展示可能的结果，实际变化结果随机。", "Cycling cards show possible outcomes. The result is random."));
        else Quantity();
    }

    private void EnchantmentNote()
    {
        string name = enchantTitle!.Text;
        string description = enchantText!.GetParsedText().Replace('\n', ' ');
        float y = layout.Footer + 50;
        float w = Math.Min(layout.Page.Width - 860, 80 + Shared.Bold.GetStringSize(name, fontSize: 24).X + Shared.Body.GetStringSize(description, fontSize: 22).X);
        float x = layout.Mid - w / 2;
        if (enchantIcon!.Texture is { } icon) canvas.DrawTextureRect(icon, new(x,y-24,48,48), false);
        float titleWidth = Math.Min(240, Shared.Bold.GetStringSize(name, fontSize: 24).X + 4);
        canvas.Text(name, x+56, y, titleWidth, 24, Shared.Bold, Paper);
        canvas.Text(description, x+76+titleWidth, y, w-76-titleWidth, 22, Shared.Body, Chip);
    }

    private void DrawRemoval()
    {
        float x = layout.Mid + 30, y = Page.MidY;
        canvas.DrawRect(new(x,y-143,7,22), new Color("e54a40"));
        canvas.Text("// CARD REMOVAL",x+22,y-132,450,16,Shared.Label,Chip);
        canvas.Text(T($"从牌组中移除「{removedTitle}」？", $"Remove {removedTitle} from your deck?"),x,y-73,640,38,Shared.Bold,Paper);
        canvas.Text(T("移除后无法撤销。", "This cannot be undone."),x,y-20,550,23,Shared.Body,Chip);
        canvas.DrawLine(new(x,y+37),new(x+490,y+37),new Color(Paper,.28f));
        canvas.Text(T("牌组数量", "Deck size"),x,y+103,102,22,Shared.Body,Paper);
        canvas.Text(deckSize.ToString(),x+110,y+103,90,39,Shared.Number,Paper,Center);
        ComparisonArrow(new(x+230,y+103));
        canvas.Text((deckSize-1).ToString(),x+260,y+103,90,39,Shared.Number,Paper,Center);
        canvas.Text(T("张", "cards"),x+350,y+103,90,22,Shared.Body,Chip);
    }
}
