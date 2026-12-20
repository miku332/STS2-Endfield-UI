using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace SpireSelect.Combat;

[HarmonyPatch]
internal static class BannerPatch
{
    [HarmonyPostfix, HarmonyPatch(typeof(NCombatStartBanner), nameof(NCombatStartBanner._Ready))]
    private static void Start(NCombatStartBanner __instance) => Mount(__instance, BannerKind.Start);

    [HarmonyPostfix, HarmonyPatch(typeof(NPlayerTurnBanner), nameof(NPlayerTurnBanner._Ready))]
    private static void Player(NPlayerTurnBanner __instance, int ____roundNumber) =>
        Mount(__instance, BannerKind.Player, ____roundNumber);

    [HarmonyPostfix, HarmonyPatch(typeof(NEnemyTurnBanner), nameof(NEnemyTurnBanner._Ready))]
    private static void Enemy(NEnemyTurnBanner __instance) => Mount(__instance, BannerKind.Enemy);

    [HarmonyPostfix, HarmonyPatch(typeof(NActBanner), nameof(NActBanner._Ready))]
    private static void Act(NActBanner __instance, int ____actIndex, ActModel ____act) =>
        Mount(__instance, BannerKind.Act, ____actIndex + 1, ____act);

    private static void Mount(Control root, BannerKind kind, int number = 0, ActModel? act = null)
    {
        var language = LocManager.Instance?.Language;
        if (language is "zhs" or "eng")
            CombatPatch.Mount(root, view => view.Banner(root, kind, number, act, language == "zhs"));
    }
}

internal sealed partial class CombatView
{
    public void Banner(Control root, BannerKind kind, int number, ActModel? act, bool zh)
    {
        var title = Need<Label>(root, kind == BannerKind.Act ? "ActName" : "Label");
        var text = title.Text.Trim();
        if (text.Length == 0 || (kind is BannerKind.Player or BannerKind.Act && number < 1)) return;
        var caption = new BannerCaption(kind, text, number, zh, act?.Id.Entry);
        if (kind == BannerKind.Player) HideArt(Need<Label>(root, "TurnNumber"));
        if (kind is BannerKind.Start or BannerKind.Act)
        {
            if (kind == BannerKind.Act) HideArt(Need<Label>(root, "ActNumber"));
            HideArt(Need<ColorRect>(root, kind == BannerKind.Act ? "%Banner" : "ColorRect"));
            // Combat start stays alive behind the first turn. Follow its title, not the long-lived backdrop.
            var original = root.SelfModulate;
            restore.Remember(root, () => root.SelfModulate = original);
            void Fade() => root.SelfModulate = new Color(original, original.A * title.Modulate.A);
            var tick = Guarded(Fade);
            var tree = root.GetTree();
            tree.ProcessFrame += tick;
            restore.Remember(tree, () => tree.ProcessFrame -= tick);
            Fade();
        }
        // The stock tweens keep running on Modulate. Only suppress each child's own drawing.
        HideArt(title);
        root.Resized += root.QueueRedraw;
        restore.Remember(root, () => root.Resized -= root.QueueRedraw);
        Paint(root, () => BannerPaint.Draw(root, caption));
    }
}
