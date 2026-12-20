using Godot;
using SpireSelect.MainMenu;

namespace SpireSelect;

internal enum DialogKind
{
    Unknown, Quit, Abandon, Disconnect, Reset, Load, Error, Mods, Timeout, DeleteProfile,
    FirstRun, Tutorial, MapSaved
}

internal enum DialogIcon { None, Check, Cross, Trash, Folder }

internal readonly struct DialogLayout
{
    public Vector2 Size { get; }
    public Rect2 Cancel { get; }
    public Rect2 Confirm { get; }
    public Rect2 Body { get; }
    public float BarTop => Size.Y - 118;
    public float Scale { get; }
    private readonly Vector2 center;
    public static float InitialWidth(DialogKind kind) => kind == DialogKind.Timeout ? 680 : 644;

    public DialogLayout(Vector2 viewport, bool paired, float width, float bodyHeight)
    {
        if (width is < 644 or > 864 || bodyHeight is < 0 or > 580)
            throw new ArgumentOutOfRangeException(nameof(bodyHeight));
        float extra = Math.Max(0, MathF.Ceiling(bodyHeight) - 40);
        Size = new(width, 370 + extra);
        Body = new(32, 164, width - 64, 40 + extra);
        float buttonWidth = (width - 84) / 2;
        Cancel = paired ? new(32, Size.Y - 96, buttonWidth, 74) : default;
        Confirm = new(paired ? width - 32 - buttonWidth : (width - buttonWidth) / 2,
            Size.Y - 96, buttonWidth, 74);
        Scale = new MenuLayout(viewport.X, viewport.Y).Scale;
        center = viewport / 2;
    }

    public Vector2 OriginIn(Transform2D parentToViewport) =>
        parentToViewport.AffineInverse() * center - Size * Scale / 2;

    public bool Highlight(bool confirm, Vector2 mouse, bool directional, bool focused, bool enabled) =>
        enabled && (confirm || Cancel.HasArea()) &&
        MenuLayout.IsHighlighted(confirm ? Confirm : Cancel, mouse, directional, focused);

    // The first-run choices have no leading icon. Reserve equal margins for native key hints.
    public static Rect2 PlainLabel(Vector2 button, bool hint)
    {
        float margin = hint ? 76 : 24;
        return new(margin, 0, button.X - margin * 2, button.Y);
    }

    public static bool Accent(DialogKind kind, bool confirm, bool paired, bool hot, bool cancelHot) =>
        hot || (confirm && !cancelHot && (kind == DialogKind.Quit || !paired));
}
