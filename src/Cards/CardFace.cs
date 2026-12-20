using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Helpers;
using static SpireSelect.UiTheme;

namespace SpireSelect.Cards;

// Outer hand slots can have their origin below the viewport. Give each visible
// element its own bounds instead of drawing on the zero-sized card holder.
internal sealed class CardFace
{
    private readonly Polygon2D frame, badge, divider, description;
    private Polygon2D? starBadge;
    private static readonly Color StarBlue = new("0062ed");
    private readonly Label kind;
    private readonly Color edge;
    private readonly Color accent;

    public CardFace(Control body, Node portraitGroup, CardRarity rarity, Color accent, Restore undo)
    {
        this.accent = accent;
        edge = rarity switch
        {
            CardRarity.Rare => new Color("edbb53"),
            CardRarity.Uncommon => new Color("71ceff"),
            CardRarity.Curse => new Color("b28dd6"),
            CardRarity.Status => new Color("9fa4a9"),
            _ => CommonCardEdge
        };
        var glow = body.GetNodeOrNull<TextureRect>("Highlight") ?? throw new InvalidOperationException("Missing highlight");
        frame = new Polygon2D { Name = "SpireCardFace", Color = edge, Polygon = CardGeometry.Frame };
        undo.Remember(frame, () => { frame.Hide(); frame.QueueFree(); });
        body.AddChild(frame);
        if (frame.GetParent() != body) throw new InvalidOperationException("Cannot attach card face");
        body.MoveChild(frame, portraitGroup.GetIndex());
        if (!CardGeometry.Ordered(glow.GetIndex(), frame.GetIndex(), portraitGroup.GetIndex()))
            throw new InvalidOperationException("Unexpected card layers");

        Shape(Ink, CardGeometry.Cut(-146, -207, 146, 207, 23));
        description = Shape(CardPaper, CardGeometry.Cut(-142, 68, 142, 203, 21));
        if (rarity is CardRarity.Rare or CardRarity.Uncommon or CardRarity.Curse or CardRarity.Status)
            Shape(edge, [new(72, 195), new(118, 195), new(118, 199), new(72, 199)]);
        else
            for (int i = 0; i < 6; i++)
            {
                int x = 77 + i * 7;
                Shape(new Color(Ink, .4f), [new(x, 199), new(x + 5, 192), new(x + 7, 192), new(x + 2, 199)]);
            }
        badge = Shape(accent, CardGeometry.Badge);
        divider = Shape(Muted, [new(0, -187), new(1, -187), new(1, -165), new(0, -165)]);
        kind = new Label
        {
            MouseFilter = Control.MouseFilterEnum.Ignore, HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center, ClipText = true,
            LabelSettings = new LabelSettings { Font = Shared.Bold, FontColor = Chip }
        };
        frame.AddChild(kind);
    }

    private Polygon2D Shape(Color color, Vector2[] polygon)
    {
        var shape = new Polygon2D { Color = color, Polygon = polygon };
        frame.AddChild(shape);
        return shape;
    }

    public void AttachStar(TextureRect icon, Restore undo)
    {
        // Keep the badge above the portrait but beneath the original label and marker.
        var border = new Polygon2D
        {
            Name = "SpireStarCost", ShowBehindParent = true, Position = icon.PivotOffset,
            Color = Ink, Polygon = CardGeometry.StarBorder
        };
        undo.Remember(border, () => { border.Hide(); border.QueueFree(); });
        icon.AddChild(border);
        if (border.GetParent() != icon) throw new InvalidOperationException("Cannot attach star cost");
        starBadge = new Polygon2D { Color = StarBlue, Polygon = CardGeometry.StarBadge };
        border.AddChild(starBadge);
    }

    public void Update(Label title, string type, Label cost, Label? starCost, bool energy, bool hand, bool focused)
    {
        if (description.Color != CardPaper)
        {
            description.Color = CardPaper;
            divider.Color = Muted;
            kind.LabelSettings.FontColor = Chip;
        }
        frame.Color = focused ? Yellow : edge;
        var font = Shared.Bold;
        var layout = CardHeader.Layout(energy || starCost != null, hand, focused, font.GetStringSize(type, fontSize: 19).X);
        var name = title.GetThemeColor("font_color");
        title.LabelSettings.FontColor = name.IsEqualApprox(StsColors.cream) ? Colors.White : name;
        Fit(title, layout.TitleLeft, layout.TitleWidth, 30);
        divider.Visible = kind.Visible = layout.TypeWidth > 0;
        if (kind.Visible)
        {
            kind.Text = type;
            divider.Position = new(122 - layout.TypeWidth, 0);
            Fit(kind, 130 - layout.TypeWidth, layout.TypeWidth, 19);
        }
        badge.Visible = energy;
        badge.Color = cost.GetThemeColor("font_color").IsEqualApprox(StsColors.cream) ? accent : KeyFill;
        if (starCost != null && starBadge != null)
            starBadge.Color = starCost.GetThemeColor("font_color").IsEqualApprox(StsColors.cream) ? StarBlue : KeyFill;
    }

    private static void Fit(Label label, float left, float width, int size)
    {
        var font = label.LabelSettings.Font;
        while (size > 16 && font.GetStringSize(label.Text, fontSize: size).X > width) size--;
        float extent = Math.Max(width, font.GetStringSize(label.Text, fontSize: size).X + 1);
        label.LabelSettings.FontSize = size;
        label.Size = new(extent, 54);
        label.Position = new(left, CardGeometry.TitleY - label.Size.Y / 2);
        label.Scale = new(width / extent, 1);
    }
}
