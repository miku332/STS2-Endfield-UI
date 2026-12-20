using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;

namespace SpireSelect.Cards;

internal enum CardAction { Select, Upgrade, Remove, Transform, Enchant, Combat }

[HarmonyPatch(typeof(NCardGrid), nameof(NCardGrid.SetCards))]
internal static class CardActionPatch
{
    internal static readonly ConditionalWeakTable<NCardGrid, CardActionView> Views = new();

    public static CardAction? Identify(Type type, string table, string key)
    {
        if (type == typeof(NDeckUpgradeSelectScreen)) return CardAction.Upgrade;
        if (type == typeof(NDeckEnchantSelectScreen)) return CardAction.Enchant;
        if (type == typeof(NDeckTransformSelectScreen)) return CardAction.Transform;
        if (type == typeof(NCombatPileCardSelectScreen)) return CardAction.Combat;
        if (type != typeof(NDeckCardSelectScreen)) return null;
        return table == "card_selection" && key == "TO_REMOVE" ? CardAction.Remove : CardAction.Select;
    }

    // SetCards runs before the screen finishes _Ready and again when a combat pile changes.
    [HarmonyPrefix]
    private static void Before(NCardGrid __instance, IReadOnlyList<CardModel> __0)
    {
        var grid = __instance;
        if (grid.GetType() != typeof(NCardGrid) || grid.GetParent() is not NCardGridSelectionScreen screen ||
            LocManager.Instance?.Language is not ("zhs" or "eng")) return;
        CardActionView? view = null;
        try
        {
            if (Views.TryGetValue(grid, out view)) { view.Refresh(__0.Count); return; }
            var type = screen.GetType();
            if (Identify(type, "", "") == null) return;
            var prefs = Read<CardSelectorPrefs>(screen, "_prefs");
            var prompt = prefs.Prompt;
            var action = Identify(type, prompt.LocTable, prompt.LocEntryKey)!.Value;
            var selection = AccessTools.Field(type, "_selectedCards");
            if (selection?.GetValue(screen) is not HashSet<CardModel>) return;
            var pile = action == CardAction.Combat ? Read<CardPile>(screen, "_pile").Type : PileType.None;
            string source = "";
            if (prompt.LocTable == "cards" && prompt.LocEntryKey.EndsWith(".selectionScreenPrompt", StringComparison.Ordinal))
                source = LocString.GetIfExists("cards", prompt.LocEntryKey.Split('.')[0] + ".title")?.GetFormattedText() ?? "";
            view = new CardActionView(screen, grid, action, prefs, selection, pile, source, LocManager.Instance.Language == "zhs");
            Views.Add(grid, view);
            view.Mount(__0.Count);
        }
        catch (Exception error)
        {
            if (view != null) view.Fail(error);
            else GD.PushWarning($"[Endfield-UI] Original card selection retained: {error.GetType().Name}");
        }
    }

    private static T Read<T>(Control screen, string field) => AccessTools.Field(screen.GetType(), field)?.GetValue(screen) is T value
        ? value : throw new MissingFieldException(screen.GetType().Name, field);
}
