using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Potions;
using MegaCrit.Sts2.Core.Nodes.Relics;
using MegaCrit.Sts2.Core.Nodes.Screens.GameOverScreen;
using MegaCrit.Sts2.Core.Nodes.Screens.RunHistoryScreen;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;

namespace SpireSelect.Modes;

// A snapshot of the current native controls, never a second load of the save.
internal sealed class HistoryData
{
    internal sealed record Player(NRunHistoryPlayerIcon Button, Texture2D? Icon, string Name);
    internal sealed record Point(NMapPointHistoryEntry Button, Texture2D? Icon, Texture2D? Quest);
    internal sealed record Act(string Title, Point[] Points);
    internal sealed record Card(NDeckHistoryEntry Button, Texture2D? Image, string Title, int Amount,
        Texture2D? Enchantment, int[] Floors);
    internal sealed record Medal(NBadge Button, Texture2D? Frame, Texture2D? Image);

    public readonly RunHistory Run;
    public readonly NRunHistoryPlayerIcon Selected;
    public readonly Player[] Players;
    public readonly NPotionHolder[] Potions;
    public readonly Medal[] Badges;
    public readonly Act[] Acts;
    public readonly NRelicBasicHolder[] Relics;
    public readonly Card[] Cards;
    public readonly int TotalCards;
    public readonly string Hp, Gold, Floor, Time, Date, Mode, Ascension, Quote, RelicInfo, DeckInfo;
    public readonly bool Locked;
    public readonly Texture2D? DreadIcon;

    private static T[] Live<T>(Node parent) where T : Node => parent.GetChildren()
        .Where(child => !child.IsQueuedForDeletion()).Cast<T>().ToArray();

    // Native history fills occupied holders first. Match their tooltips to saved slots.
    public static int[] PotionSlots(int count, int[] slots)
    {
        var all = Enumerable.Range(0, count);
        if (slots.Length > count || slots.Any(i => i < 0 || i >= count) || slots.Distinct().Count() != slots.Length)
            return all.ToArray();
        return slots.Concat(all.Except(slots)).ToArray();
    }

    public HistoryData(NRunHistory screen, RunHistory run, NRunHistoryPlayerIcon selected)
    {
        Run = run;
        Selected = selected;
        string LabelText(string name) => screen.GetNode<Label>("%" + name).Text;
        string Rich(string name) => screen.GetNode<RichTextLabel>("%" + name).GetParsedText();
        Hp = LabelText("HpLabel");
        Gold = screen.GetNode<Control>("%Gold").Visible ? LabelText("GoldLabel") : "";
        Floor = LabelText("FloorNumLabel");
        Time = LabelText("RunTimeLabel");
        Mode = Rich("GameModeLabel");
        Quote = Rich("DeathQuoteLabel");
        Date = DateTimeOffset.FromUnixTimeSeconds(run.StartTime).ToLocalTime().ToString("yyyy.MM.dd    HH:mm");
        Ascension = selected.GetNode<Label>("%AscensionLabel").Text;
        if (run.GameMode == GameMode.Dread)
        {
            foreach (var path in new[] { "%AscensionIconDread", "%AscensionIconDreadLoss" })
                if (selected.GetNodeOrNull<TextureRect>(path) is { Visible: true } badge) DreadIcon = badge.Texture;
        }
        Locked = selected.GetNode<Control>("%AchievementLock").Visible;
        Players = Live<NRunHistoryPlayerIcon>(screen.GetNode("%PlayerIconContainer")).Select(b =>
            new Player(b, b.GetNode<TextureRect>("%Icon").Texture,
                SaveUtil.CharacterOrDeprecated(b.Player.Character).Title.GetFormattedText())).ToArray();
        if (!Players.Any(p => p.Button == selected)) throw new InvalidOperationException("Missing history player");

        Potions = Live<NPotionHolder>(screen.GetNode("%PotionHolders"));
        Array.Sort(PotionSlots(Potions.Length, selected.Player.Potions.Select(p => p.SlotIndex).ToArray()), Potions);
        var badges = screen.GetNode<Control>("%BadgeContainer");
        Badges = badges.Visible ? Live<NBadge>(badges).Select(b => new Medal(b,
            b.GetNode<TextureRect>("%BadgeHolder").Texture, b.GetNode<TextureRect>("%Icon").Texture)).ToArray() : [];

        Point ReadPoint(NMapPointHistoryEntry node)
        {
            var quest = node.GetNode<TextureRect>("%QuestIcon");
            return new(node, node.GetNode<TextureRect>("%Icon").Texture, quest.Visible ? quest.Texture : null);
        }
        var acts = screen.GetNode<Control>("%MapPointHistory").GetNode<Control>("%Acts");
        Acts = Live<NActHistoryEntry>(acts).Select(a => new Act(a.GetNode<Label>("%Title").Text,
            a.Entries.Select(ReadPoint).ToArray())).ToArray();
        Relics = Live<NRelicBasicHolder>(screen.GetNode("%RelicsContainer"));
        RelicInfo = Rich("RelicHistory/Header");
        DeckInfo = Rich("DeckHistory/Header");
        Cards = ReadCards(Live<NDeckHistoryEntry>(screen.GetNode("%CardContainer")));
        TotalCards = Cards.Sum(c => c.Amount);
    }

    internal static Card[] ReadCards(IEnumerable<NDeckHistoryEntry> entries)
    {
        var amount = AccessTools.Field(typeof(NDeckHistoryEntry), "_amount")
            ?? throw new MissingFieldException("History card amount");
        return entries.Select(entry =>
        {
            Texture2D? image = null;
            try { image = entry.Card.Portrait; }
            catch (Exception e) { GD.PushWarning($"[Endfield-UI] History card art: {e.GetType().Name}"); }
            return new Card(entry, image, entry.Card.Title, (int)amount.GetValue(entry)!,
                entry.Card.Enchantment?.Icon, entry.FloorsAddedToDeck.ToArray());
        }).ToArray();
    }
}
