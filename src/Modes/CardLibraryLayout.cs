using Godot;
using MegaCrit.Sts2.Core.Nodes.Screens.CardLibrary;

namespace SpireSelect.Modes;

internal readonly record struct CardLibraryLayout(ModeLayout Menu)
{
    public const int GridOffset = -19; // The native first row starts 80 units below the grid origin.
    public Rect2 Grid => new(408, 127, Menu.Page.Width - 408, Menu.Page.BarTop - 127);
    public Rect2 Track => new(Menu.Page.Width - 72, 187, 48, Grid.Size.Y - 131);
    public float ContentWidth => Grid.Size.X - 144;
    public Rect2 Search => new(Menu.Page.Width - 378, 37, 320, 52);
    public Rect2 Back => new(55, Menu.Page.BarTop + 16, 162, 72);
    public Rect2 Pool(int i) => Menu.Count > 8
        ? new(55 + i % 5 * 63, Menu.Page.Top + 222 + i / 5 * 73, 55, 63)
        : new(55 + i % 4 * 79, Menu.Page.Top + 222 + i / 4 * 73, 70, 63);
    public Rect2 Filter(int i) => i < 8
        ? new(55 + i % 2 * 158, Menu.Page.Top + (i < 4 ? 449 : 646) + i % 4 / 2 * 58, 149, 49)
        : new(55 + (i - 8) * 63, Menu.Page.Top + 844, 55, 49);
    public Rect2 Sort(int i) => new(Menu.Page.Width - (i switch { 0 => 953, 1 => 809, 2 => 685, _ => 561 }),
        37, i switch { 0 => 137, 3 => 157, _ => 117 }, 52);
    public Rect2 Option(int i) => new(Menu.Page.Width - (i switch { 0 => 580, 1 => 368, _ => 198 }),
        Menu.Page.BarTop + 20, i == 0 ? 202 : 160, 64);

    public static Rect2 Underline(Rect2 box, bool selected, float sweep)
    {
        const float height = 4;
        float width = Mathf.Lerp(selected ? 24f : 0f, box.Size.X - 10, sweep);
        return new(box.Position.X, box.End.Y - height, width, height);
    }

    public static (int Index, bool Descending) SortKey(SortingOrders order) => order switch
    {
        SortingOrders.RarityAscending or SortingOrders.RarityDescending => (0, order == SortingOrders.RarityDescending),
        SortingOrders.TypeAscending or SortingOrders.TypeDescending => (1, order == SortingOrders.TypeDescending),
        SortingOrders.CostAscending or SortingOrders.CostDescending => (2, order == SortingOrders.CostDescending),
        SortingOrders.AlphabetAscending or SortingOrders.AlphabetDescending => (3, order == SortingOrders.AlphabetDescending),
        _ => (-1, false)
    };
}
