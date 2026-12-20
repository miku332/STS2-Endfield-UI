using Godot;

namespace SpireSelect.Rewards;

internal readonly struct RelicDetailLayout(Vector2 viewport, float tipHeight, bool cardTip)
{
    public static readonly Vector2 Size = new(930, 404);
    public static readonly Vector2 Button = new(72, 88);
    public float Scale => Math.Min(viewport.X / 1800, viewport.Y / 1080);
    public Rect2 Panel => new((viewport - Size * Scale) / 2, Size * Scale);
    public Rect2 TipAnchor => Panel.GrowIndividual(22 * Scale, 0, 22 * Scale, 0);
    // Long keyword stacks and card previews can occupy both sides of the panel.
    public bool Below => cardTip || tipHeight > 146 * Scale;
    public Rect2 Arrow(bool next)
    {
        var offset = Below ? new Vector2(next ? 858 : 0, 422) : new Vector2(next ? 978 : -120, 158);
        return new(Panel.Position + offset * Scale, Button * Scale);
    }
}
