using Godot;

namespace SpireSelect.Modes;

internal readonly record struct StatsLayout(ModeLayout Menu)
{
    public const int Capacity = 5;
    public int Visible => Math.Min(Capacity, Menu.Count);
    public int Last => Math.Max(0, Menu.Count - Capacity);
    public int Scroll(int start, int steps) => Math.Clamp(start + steps, 0, Last);
    public int Reveal(int start, int index) => Math.Clamp(start, Math.Max(0, index - Capacity + 1), Math.Min(index, Last));
    public Rect2 Tab(int index) => new(365 + index * 146, 29, 141, 68);
    public Rect2 Strip => new(705, 29, Menu.Page.Width - 763, 68);
    public Rect2 Arrow(bool right) => new(right ? Strip.End.X - 51 : Strip.Position.X, 29, 51, 68);
    private float Margin => Last > 0 ? 60 : 0;
    private float Pitch => Math.Min(209, (Strip.Size.X - 2 * Margin + 9) / Capacity);
    public Rect2 Slot(int column) => new(Strip.GetCenter().X - (Visible * Pitch - 9) / 2 + column * Pitch, 29, Pitch - 9, 68);
    public Rect2 Rail => new(Slot(0).Position.X, 106, Math.Max(0, Visible * Pitch - 9), 3);
    public Rect2 Thumb(int start)
    {
        float unit = Rail.Size.X / Math.Max(1, Menu.Count);
        return new(Rail.Position.X + unit * start, 106, unit * Visible, 3);
    }
    public Rect2 Stage => new(0, 127, Menu.Page.Width * 920 / 1920, Menu.Page.BarTop - 127);
    public float Details => (Stage.End.X + Menu.Page.Width - 849) / 2;
    public Rect2 Toggle => new(Menu.Page.Width - 244, Menu.Page.BarTop + 20, 186, 64);
    public Rect2 Summary(int index)
    {
        float step = Math.Min(610, (Menu.Page.Width - 78) / 3);
        return new(Menu.Page.Width / 2 - step * 1.5f + index % 3 * step + 18,
            Menu.Page.Top + 293 + index / 3 * 214, step - 36, 186);
    }

    public static float WinFraction(int wins, int losses) =>
        wins > 0 ? wins / ((float)wins + losses) : 0;
}
