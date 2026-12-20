using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.Events.Custom;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;

namespace SpireSelect.Shops;

[HarmonyPatch(typeof(NMerchantInventory), nameof(NMerchantInventory.Open))]
internal static class ShopPatch
{
    private static readonly ConditionalWeakTable<NMerchantInventory, ShopView> Views = new();

    // Restore the stock controls to the visible tree before the game chooses controller focus.
    private static void Prefix(NMerchantInventory __instance)
    {
        var screen = __instance;
        try
        {
            if (!Views.TryGetValue(screen, out var view))
            {
                var language = LocManager.Instance?.Language;
                if (language is not ("zhs" or "eng") || screen.Inventory is not { IsBlitzShop: false } inventory) return;
                var merchant = screen.GetParent() as NFakeMerchant;
                if (merchant != null)
                {
                    if (screen.GetType() != typeof(NFakeMerchantInventory) || merchant.Inventory != screen ||
                        inventory is not { CharacterCardEntries.Count: 0, ColorlessCardEntries.Count: 0,
                            RelicEntries.Count: FakeShopLayout.Count, PotionEntries.Count: 0, CardRemovalEntry: null }) return;
                }
                else if (screen.GetType() != typeof(NMerchantInventory) || screen.GetParent() is not NStandardMerchantRoom ||
                    inventory is not { CharacterCardEntries.Count: 5, ColorlessCardEntries.Count: 2,
                        RelicEntries.Count: 3, PotionEntries.Count: 3, CardRemovalEntry: not null }) return;
                view = new ShopView(screen, language == "zhs", merchant);
                Views.Add(screen, view);
                view.Attach();
                GD.Print(merchant == null ? "[Endfield-UI] Shop UI attached" : "[Endfield-UI] Fake merchant UI attached");
            }
            view.Show();
        }
        catch (Exception error) { Release(screen, error); }
    }

    internal static void Release(NMerchantInventory screen, Exception? error = null)
    {
        if (Views.TryGetValue(screen, out var view) && Views.Remove(screen)) view.Dispose();
        if (error != null) GD.PushWarning($"[Endfield-UI] Original shop retained: {error.GetType().Name}");
    }
}
