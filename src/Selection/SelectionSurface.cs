using Godot;

namespace SpireSelect.Selection;

// Only the outside edges bleed. Artwork, text and input use the original coordinates.
internal readonly struct SelectionSurface
{
    public Rect2 Background { get; }
    public Rect2 Info { get; }
    public Rect2 Footer { get; }
    public float FooterTop => Footer.Position.Y;

    public Rect2 BlitzHelp { get; }
    public Rect2 DreadHelp => new(450, BlitzHelp.Position.Y, 172, 50);
    public Rect2 Rotation => new(86, BlitzHelp.Position.Y + 671, 550, 84);
    public Rect2 WaitingPanel { get; }
    public Rect2 PartyAction { get; }
    private readonly float rowHeight;
    public Rect2 PartyHeader { get; }
    public Rect2 PartyRow(int index) => new(PartyHeader.Position.X, PartyHeader.End.Y + rowHeight * index, PartyHeader.Size.X, rowHeight);
    public Rect2 Invite(int count) => new(PartyHeader.Position.X, PartyRow(count).Position.Y + 18, PartyHeader.Size.X, 60);
    public Rect2 InviteBounds(int count, Transform2D parent, Transform2D overlay) =>
        parent.AffineInverse() * overlay * Invite(count);
    public float PartyPortraitX { get; }
    public float PartyPortraitScale { get; }
    public Vector2 PartyPortraitOrigin { get; }

    public static (float Center, float Scale) Chain(int links, bool breaking)
    {
        float length = Math.Max(1, links) * (breaking ? 85f : 70f);
        float scale = Math.Min(1, 506 / length);
        return (102 + length * scale / 2, scale);
    }

    public SelectionSurface(float width, float height, float zoom) : this(width, height, zoom, false) { }

    public SelectionSurface(float width, float height, float zoom, bool sideParty)
    {
        var contentTop = (height - 1080) * .5f;
        rowHeight = sideParty ? 84 : 76;
        BlitzHelp = new(sideParty ? 464 : width - 248, contentTop + 46, 172, 50);
        PartyHeader = new(width - 438, contentTop + (sideParty ? 33 : 29), 366, 74);
        PartyPortraitX = 1048 + (width - 1920) * .5f;
        PartyPortraitScale = Math.Min(1, .86f + (width - 1920) / 1000);
        // 0.115.0 shakes the parent menu by up to 5 units × 4, before our UI scale.
        // Allow four more units for rounding and fractional window sizes.
        var bleed = 24f / zoom;
        const float footerHeight = 185;
        var top = height - footerHeight;
        // Anchor the solo portrait's crop line to the footer, even on taller windows.
        // A fixed reference keeps idle motion and floating effects from moving the scene.
        PartyPortraitOrigin = new(PartyPortraitX, top - (1080 - footerHeight) * PartyPortraitScale);
        WaitingPanel = sideParty ? new(PartyHeader.Position.X, top - 116, PartyHeader.Size.X, 70)
            : new(width / 2 - 368, top - 140, 736, 122);
        PartyAction = sideParty ? new(width - 340, top + 46, 268, 92) : new(width - 334, top + 46, 262, 94);
        Background = new Rect2(0, 0, width, height).Grow(bleed);
        Info = new Rect2(0, 0, 641, top).GrowIndividual(bleed, bleed, 0, 0);
        Footer = new Rect2(0, top, width, footerHeight).GrowIndividual(bleed, 0, bleed, bleed);
    }
}
