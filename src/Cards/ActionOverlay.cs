using Godot;
using MegaCrit.Sts2.Core.Nodes.Combat;
using static SpireSelect.UiTheme;

namespace SpireSelect.Cards;

internal readonly struct ActionLayout(DeckLayout page)
{
    public float MidY => (205 + page.Footer) / 2;
    public Rect2 Peek => new(316, page.Footer + 12, 76, 76);
    public float PairScale(int n) => Math.Min(1.42f, (page.Mid - page.SideInset - 105) / (Math.Max(1, n) * 332));
    public Vector2 Pair(bool after, int i, int n)
    {
        float stride = PairScale(n) * 332;
        float offset = n == 1 ? 318 : 105 + stride * n / 2;
        return new(page.Mid + (after ? offset : -offset) + (i - (n - 1) * .5f) * stride, MidY + 30);
    }
    public float RowScale(int n) => Math.Min(1.42f, (page.Page.Width - 2 * page.SideInset) / (Math.Max(1, n) * 354));
    public Vector2 Row(int i, int n) => new(page.Mid + (i - (n - 1) * .5f) * 354 * RowScale(n), MidY);
    public Vector2 Removed => new(page.Mid - 307, MidY);
}

// Only the game's enabled controls receive input. The drawn layer is mouse-transparent.
internal abstract class ActionOverlay(Control screen, bool zh) : DeckOverlay(screen, zh)
{
    private readonly NPeekButton peek = screen.GetNode<NPeekButton>("%PeekButton");
    private readonly ColorRect blur = new() { MouseFilter = Control.MouseFilterEnum.Ignore };
    protected ActionLayout Page => new(layout);
    protected string T(string cn, string en) => chinese ? cn : en;

    protected void MountActions()
    {
        // The shared overlay backstop is owned by the stack. Keep the blur local to this screen.
        root.AddChild(blur);
        undo.Remember(blur, () => { blur.Hide(); blur.QueueFree(); });
        root.MoveChild(blur, 0);
        blur.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        Frost(blur, 1.35f);
        undo.Geometry(peek);
        int z = peek.ZIndex;
        undo.Remember(peek, () => peek.ZIndex = z);
        peek.ZIndex = 1;
        peek.PivotOffset = Vector2.Zero;
        Attach();
        if (!disposed) GD.Print($"[Endfield-UI] {root.GetType().Name} card actions bound");
    }

    protected bool Browsing(ref HashCode hash)
    {
        bool active = !peek.IsPeeking;
        if (canvas.Visible != active) canvas.Visible = active;
        if (blur.Visible != active) blur.Visible = active;
        Fit(peek, Page.Peek);
        hash.Add(active);
        return active;
    }

    protected void Header(string cn, string en, string message, Texture2D? icon = null)
    {
        float end = layout.Page.Width - 90;
        canvas.DrawLine(new(90,205),new(end,205),new Color(Paper,.3f));
        if (chinese) canvas.Text("// " + en, 90,119,560,16,Shared.Label,Paper);
        canvas.Text(T(cn,en),90,chinese ? 159 : 144,570,42,chinese ? Shared.Bold : Shared.Label,Paper);
        if (message.Length == 0) return;
        float w = Math.Min(end-800,Shared.Body.GetStringSize(message,fontSize:23).X+5);
        float x = end-w;
        canvas.Text(message,x,144,w,23,Shared.Body,Paper,Right);
        if (icon != null) canvas.DrawTextureRect(icon,new(x-68,115,58,58),false);
        else canvas.DrawLine(new(x-28,156),new(x-20,132),Yellow,7,true);
    }

    protected void Note(string text) => canvas.Text(text,424,layout.Footer+50,layout.Page.Width-848,22,Shared.Body,Chip,Center);

    // Native preview holders use a zero-sized origin at the card center.
    protected void Place(Control node, Vector2 point, float zoom)
    {
        var local = node.GetParent<Control>().GetGlobalTransform().AffineInverse() * canvas.GetGlobalTransform();
        var scale = local.Scale * zoom;
        var position = local * point;
        if (!node.Scale.IsEqualApprox(scale)) node.Scale = scale;
        if (!node.Position.IsEqualApprox(position)) node.Position = position;
    }
}
