using Godot;

namespace SpireSelect.Modes;

internal readonly struct ResumeLayout(ModeLayout layout)
{
    public Rect2 Stats => Box(82, 351, 674, 122);
    public Rect2 BlitzHealth => Box(82, 351, 282, 122);
    public Rect2 BlitzAct => Box(364, 351, 188, 122);
    public Rect2 BlitzFloor => Box(552, 351, 204, 122);
    public Rect2 Row(int index) => Box(82, 595 + 83 * index, 674, 83);
    public Rect2 Ready => new(layout.Left + 1542, layout.Page.BarTop + 16, 296, 72);
    public Rect2 Cancel => new(layout.Left + 82, layout.Page.BarTop + 17, 206, 70);
    public Rect2 Note => new(layout.Left + 365, layout.Page.BarTop + 16, 1090, 72);
    public Rect2 Art => new(layout.Left + 780, 0, layout.Page.Width - layout.Left - 780, layout.Page.BarTop);
    public Vector2 HeroOrigin => new(layout.Left + 1372, layout.Page.Top - 4);

    // Keep the approved Ironclad framing. Fit the other portraits using the solo crop line.
    public Vector2 BlitzOrigin => new(HeroOrigin.X, layout.Page.BarTop - 980);
    public static float BlitzScale(string character) => character == "IRONCLAD" ? 1 : 980f / 895;

    // The game's character viewport extends beyond the screen vertically.
    public float ArtScale(Vector2 size) => Math.Min(size.X / layout.Page.Width, size.Y / layout.Page.Height);
    public Rect2 Source(Vector2 size)
    {
        float scale = ArtScale(size);
        var shift = (size - new Vector2(layout.Page.Width, layout.Page.Height) * scale) / 2;
        return new(shift + Art.Position * scale, Art.Size * scale);
    }

    private Rect2 Box(float x, float y, float w, float h) => new(layout.Left + x, layout.Page.Top + y, w, h);
}
