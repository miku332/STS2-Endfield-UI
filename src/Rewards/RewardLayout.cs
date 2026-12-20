using Godot;
using MegaCrit.Sts2.Core.Rewards;

namespace SpireSelect.Rewards;

internal static class RewardLayout
{
    // Keep the game's 35px scroll origin, 400px viewport and 86px button height.
    public const float Zoom = 486f / 402f;
    public const int Gap = 12;
    public const float ScrollHeight = 400;
    public static readonly Rect2 Track = new(520, 99, 45, ScrollHeight * Zoom);
    // Wheel and controller motion use a nonzero list origin. Native Range.Value omits it.
    public static float ScrollRatio(float y, float height) => DarkScrollbar.Progress(35 - y, height - ScrollHeight);
    public static readonly Vector2 Header = new(264, 9);
    public static Vector2 MaskPosition(Vector2 listOrigin) => new Vector2(21, 99) - listOrigin * Zoom;
    public static string Subtitle(bool eventRewards) => eventRewards ? "EVENT REWARDS" : "COMBAT REWARDS";

    // The shared black backstop already absorbs 85% of the light at full opacity.
    public static float EventLight(float opacity) => .31f / Math.Max(.15f, 1 - opacity);

    // The 72px native scroll handle extends beyond the track on both sides.
    public static float TipGap(bool scrolling) => scrolling ? 100 : 24;

    // NProceedButton slides to x = 1583 / 1920 of the viewport. Allow for its hint and hover.
    public static bool TipFitsRight(float rowEnd, float width, bool scrolling) =>
        rowEnd + TipGap(scrolling) + 360 + 40 <= width * (1583f / 1920);

    public static string? Category(Type type) => type == typeof(GoldReward) ? "GOLD" :
        type == typeof(PotionReward) ? "POTION" : type == typeof(RelicReward) ? "RELIC" :
        type == typeof(CardReward) || type == typeof(SpecialCardReward) ? "CARD REWARD" :
        type == typeof(CardRemovalReward) ? "CARD REMOVAL" : type == typeof(CardUpgradeReward) ? "CARD UPGRADE" : null;
}
