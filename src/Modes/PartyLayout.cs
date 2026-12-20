using Godot;

namespace SpireSelect.Modes;

// Whole-row scrolling keeps a native button and its painted image on the same page.
internal readonly record struct PartyGrid(int Count, int Columns, int VisibleRows, Rect2 Window)
{
    public int Rows => (Count + Columns - 1) / Columns;
    public int Last => Math.Max(0, Rows - VisibleRows);
    public int Start(int first, int focus = -1)
    {
        if (focus >= 0 && focus < Count)
        {
            int row = focus / Columns;
            first = Math.Clamp(first, row - VisibleRows + 1, row);
        }
        return Math.Clamp(first, 0, Last);
    }

    public Rect2 Cell(int index, int first)
    {
        int row = index / Columns - first;
        if (index < 0 || index >= Count || row < 0 || row >= VisibleRows) return default;
        int col = index % Columns;
        return Columns == 3
            ? new(Window.Position + new Vector2(col * 315, row * 77), new(299, 68))
            : new(Window.Position + new Vector2(col * 98, row * 56), new(48, 48));
    }

    public Rect2 Track => new(Window.End.X - 16, Window.Position.Y, 24, Window.Size.Y);
    public float ThumbHeight => Math.Max(18, Window.Size.Y * VisibleRows / Math.Max(Rows, 1));
    public float Travel => Window.Size.Y - ThumbHeight;
    public float ThumbY(int first) => Window.Position.Y + Travel * first / Math.Max(1, Last);
    public int Drag(float top) => Travel <= 0 ? 0 : Start((int)MathF.Round((top - Window.Position.Y) / Travel * Last));
}

internal static class PartyLayout
{
    public static readonly Vector2 Size = new(1512, 790);
    public static readonly Rect2 Portrait = new(0, 0, 458, 471), Back = new(39, 712, 155, 64);
    public static float Scale(Vector2 viewport) => Math.Min(viewport.X / 1920, viewport.Y / 1080);
    public static Vector2 Origin(Vector2 viewport) => (viewport - Size * Scale(viewport)) / 2;

    public static PartyGrid[] Sections(int relics, int potions, int groups)
    {
        int rows = Math.Clamp((relics + 9) / 10, 1, 3);
        int height = rows * 56 - 8;
        int deckTop = 284 + height;
        int cards = (666 - deckTop + 9) / 77;
        return [new(relics, 10, rows, new(510, 84, 950, height)),
            new(potions, 10, 1, new(510, 160 + height, 950, 48)),
            new(groups, 3, cards, new(510, deckTop, 950, cards * 77 - 9))];
    }
}
