using Godot;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;

namespace SpireSelect.Modes;

internal sealed partial class CompendiumView : SubmenuView
{
    private sealed record Entry(NButton Button, TextureRect Art, Label Title, string Caption,
        RichTextLabel? Description = null)
    {
        public Rect2 Box;
        public ButtonState State;
    }

    private readonly HBoxContainer top, bottom;
    private readonly Entry[] entries;
    private readonly int cards;
    private int selected;
    private CompendiumLayout Library => new(layout, entries.Length - cards);
    protected override int Count => cards;
    protected override Rect2 BackBox => Library.Back;
    protected override float TowerOpacity => .31f;

    public CompendiumView(NCompendiumSubmenu screen, bool zh) : base(screen, zh)
    {
        top = screen.GetNode<HBoxContainer>("MarginContainer/VBoxContainer/TopRow");
        bottom = screen.GetNode<HBoxContainer>("%BottomRow");
        var items = new List<Entry>();
        void Card(string name, string caption)
        {
            var button = top.GetNode<NShortSubmenuButton>(name);
            if (!button.Visible && name == "BestiaryButton") return;
            items.Add(new(button, button.GetNode<TextureRect>("SubmenuPortrait"),
                button.GetNode<Label>("Title"), caption, button.GetNode<RichTextLabel>("Description")));
        }
        void Shortcut(string name, string caption)
        {
            var button = bottom.GetNode<NCompendiumBottomButton>(name);
            if (!button.Visible && name == "RunHistoryButton") return;
            items.Add(new(button, button.GetNode<TextureRect>("Icon"), button.GetNode<Label>("Label"), caption));
        }

        Card("CardLibraryButton", "CARD LIBRARY");
        Card("RelicCollectionButton", "RELIC COLLECTION");
        Card("PotionLabButton", "POTION LAB");
        Card("BestiaryButton", "BESTIARY");
        cards = items.Count;
        Shortcut("StatisticsButton", "CHARACTER STATS");
        Shortcut("RunHistoryButton", "RUN HISTORY");
        entries = items.ToArray();
        foreach (var row in new[] { top, bottom })
            if (row.GetChildren().OfType<Control>().Any(c => c.Visible && !items.Any(e => e.Button == c)))
                throw new InvalidOperationException("Unknown compendium entry");
    }

    protected override void Mount()
    {
        // Keep the game's signals, native focus and click handling. Fade the rows, since
        // the stock hover tween writes to each individual button's modulation and scale.
        foreach (var row in new[] { top, bottom })
        {
            restore.Fade(row);
            row.SortChildren += Align;
            restore.Remember(row, () =>
            {
                row.SortChildren -= Align;
                if (row.IsInsideTree()) row.QueueSort();
            });
        }
        for (int i = 0; i < entries.Length; i++)
        {
            var b = entries[i].Button;
            restore.Geometry(b);
            var minimum = b.CustomMinimumSize;
            var clip = b.ClipContents;
            var left = b.FocusNeighborLeft;
            var right = b.FocusNeighborRight;
            var up = b.FocusNeighborTop;
            var down = b.FocusNeighborBottom;
            restore.Remember(b, () =>
            {
                b.CustomMinimumSize = minimum;
                b.ClipContents = clip;
                b.FocusNeighborLeft = left;
                b.FocusNeighborRight = right;
                b.FocusNeighborTop = up;
                b.FocusNeighborBottom = down;
            });
            b.CustomMinimumSize = Vector2.Zero;
            b.ClipContents = true;
        }
    }

    private void ConnectFocus()
    {
        for (int i = 0; i < entries.Length; i++)
        {
            var b = entries[i].Button;
            var links = Library.Neighbors(i);
            b.FocusNeighborLeft = entries[links.Left].Button.GetPath();
            b.FocusNeighborRight = entries[links.Right].Button.GetPath();
            b.FocusNeighborTop = entries[links.Up].Button.GetPath();
            b.FocusNeighborBottom = entries[links.Down].Button.GetPath();
        }
    }

    protected override void Refresh(Vector2 mouse, bool resized, ref HashCode hash)
    {
        if (resized) ConnectFocus();
        float seconds = (float)screen.GetProcessDeltaTime();
        bool motion = ButtonPatch.Motion;
        for (int i = 0; i < entries.Length; i++)
        {
            var e = entries[i];
            var b = e.Button;
            if (!b.Visible || e.Art.Texture == null || string.IsNullOrWhiteSpace(e.Title.Text))
                throw new InvalidOperationException("Missing compendium entry " + b.Name);
            if (resized) e.Box = Library.Box(i, 0);
            bool hot = ModeLayout.Highlighted(e.Box, mouse, directional, b.HasFocus(), b.IsEnabled);
            if (hot && i < cards) selected = i;
            e.State = e.State.Step(b.IsEnabled, hot, hot && ButtonPatch.Pressed(b), seconds, motion);
            e.Box = Library.Box(i, Mathf.SmoothStep(0, 1, e.State.Sweep));
            hash.Add(e.State);
            hash.Add(b.IsEnabled);
            hash.Add(e.Title.Text);
            hash.Add(e.Description?.Text);
            hash.Add(e.Art.Texture);
        }
        hash.Add(selected);
    }

    protected override void AlignContent()
    {
        // Both rows are nested under the centered margin container, not at the screen origin.
        var topOffset = top.GlobalPosition - screen.GlobalPosition;
        var bottomOffset = bottom.GlobalPosition - screen.GlobalPosition;
        for (int i = 0; i < entries.Length; i++)
            Place(entries[i].Button, entries[i].Box, i < cards ? topOffset : bottomOffset);
    }
}
