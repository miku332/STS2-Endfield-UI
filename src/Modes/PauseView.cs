using Godot;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens.PauseMenu;

namespace SpireSelect.Modes;

internal sealed partial class PauseView : SubmenuView
{
    private sealed class Row(NPauseMenuButton button, Label label)
    {
        public readonly NPauseMenuButton Button = button;
        public readonly Label Label = label;
        public readonly string Key = button.Name.ToString();
        public ButtonState State;
        public Rect2 Box;
        public string Text = "";
        public bool Enabled;
    }

    private readonly VBoxContainer panel, list;
    private readonly Label title;
    private readonly Dictionary<NPauseMenuButton, Row> known = new();
    private readonly List<Row> rows = new();
    private PauseLayout menu;
    private int first;
    private string heading = "";
    private bool initial = true, showDefault = true;
    protected override int Count => rows.Count;
    protected override bool FullPage => false;

    public PauseView(NPauseMenu screen, bool zh) : base(screen, zh)
    {
        panel = screen.GetNode<VBoxContainer>("PanelContainer");
        list = panel.GetNode<VBoxContainer>("ButtonContainer");
        title = panel.GetNode<Label>("PausedText/Label");
        if (panel.ClipContents || list.ClipContents || !list.HasNode("Resume"))
            throw new InvalidOperationException("Unsupported pause menu hierarchy");
    }

    protected override void Mount()
    {
        restore.Fade(panel);
        screen.GuiInput += Scroll;
        restore.Remember(screen, () => screen.GuiInput -= Scroll);
        list.SortChildren += Align;
        restore.Remember(list, () =>
        {
            list.SortChildren -= Align;
            if (list.IsInsideTree()) list.QueueSort();
        });
    }

    private Row Register(NPauseMenuButton button)
    {
        var row = new Row(button, button.GetNode<Label>("Label"));
        restore.Geometry(button);
        var up = button.FocusNeighborTop;
        var down = button.FocusNeighborBottom;
        restore.Remember(button, () =>
        {
            button.FocusNeighborTop = up;
            button.FocusNeighborBottom = down;
        });
        button.PivotOffset = Vector2.Zero;
        known.Add(button, row);
        return row;
    }

    // Other mods may insert buttons after Initialize or toggle several at once.
    protected override bool Prepare()
    {
        bool changed = false;
        int count = 0, children = list.GetChildCount();
        for (int i = 0; i < children; i++)
        {
            if (list.GetChild(i) is not Control { Visible: true } node || node.IsQueuedForDeletion()) continue;
            if (node is not NPauseMenuButton b)
                throw new InvalidOperationException("Custom pause control: " + node.Name);
            if (!known.TryGetValue(b, out var row)) row = Register(b);
            if (count == rows.Count) { rows.Add(row); changed = true; }
            else if (rows[count] != row) { rows[count] = row; changed = true; }
            if (row.Enabled != b.IsEnabled) changed = true;
            row.Enabled = b.IsEnabled;
            row.Text = row.Label.Text;
            if (string.IsNullOrWhiteSpace(row.Text)) throw new InvalidOperationException("Missing pause label: " + row.Key);
            count++;
        }
        if (count == 0) throw new InvalidOperationException("Missing pause actions");
        if (count < rows.Count) { rows.RemoveRange(count, rows.Count - count); changed = true; }
        if (changed)
        {
            var active = rows.Where(r => r.Enabled && r.Button.FocusMode != Control.FocusModeEnum.None).ToArray();
            for (int i = 0; i < active.Length; i++)
            {
                active[i].Button.FocusNeighborTop = active[(i + active.Length - 1) % active.Length].Button.GetPath();
                active[i].Button.FocusNeighborBottom = active[(i + 1) % active.Length].Button.GetPath();
            }
        }
        return changed;
    }

    private void Scroll(InputEvent input)
    {
        if (menu.Last == 0 || NModalContainer.Instance?.OpenModal != null ||
            input is not InputEventMouseButton { Pressed: true } e || !menu.Panel.HasPoint(canvas.GetLocalMousePosition())) return;
        int step = e.ButtonIndex switch { MouseButton.WheelDown => 1, MouseButton.WheelUp => -1, _ => 0 };
        if (step == 0) return;
        first = menu.Start(first + step, -1);
        screen.AcceptEvent();
    }

    protected override void Refresh(Vector2 mouse, bool resized, ref HashCode hash)
    {
        if (resized) menu = new(layout, rows[^1].Key is "SaveAndQuit" or "Disconnect");
        first = menu.Start(first, directional ? rows.FindIndex(r => r.Button.HasFocus()) : -1);
        heading = title.Text;
        if (string.IsNullOrWhiteSpace(heading)) throw new InvalidOperationException("Missing pause title");
        hash.Add(heading);
        hash.Add(first);
        float seconds = (float)screen.GetProcessDeltaTime();
        bool motion = ButtonPatch.Motion && !initial;
        int hot = -1;
        for (int i = 0; i < Count; i++)
        {
            var row = rows[i];
            row.Box = menu.Box(i, first);
            if (row.Box.HasArea() && ModeLayout.Highlighted(row.Box, mouse, directional, row.Button.HasFocus(), row.Enabled)) hot = i;
        }
        if (hot >= 0 || directional) showDefault = false;
        if (showDefault && NModalContainer.Instance?.OpenModal == null)
            hot = rows.FindIndex(r => r.Key == "Resume" && r.Box.HasArea() && r.Enabled);
        for (int i = 0; i < Count; i++)
        {
            var row = rows[i];
            row.State = row.State.Step(row.Enabled && row.Box.HasArea(), hot == i,
                hot == i && ButtonPatch.Pressed(row.Button), seconds, motion);
            hash.Add(row.Text);
            hash.Add(row.State);
        }
        initial = false;
    }

    protected override void AlignContent()
    {
        // Keep every control under its original parent so mod code can still find and reorder it.
        var transform = list.GetGlobalTransform().AffineInverse() * canvas.GetGlobalTransform();
        foreach (var row in rows)
        {
            var b = row.Button;
            if (!GodotObject.IsInstanceValid(b) || !b.Visible || b.GetParent() != list) continue;
            if (!row.Box.HasArea())
            {
                b.Position = transform * new Vector2(-4096, -4096);
                continue;
            }
            var size = row.Box.Size.Max(b.GetCombinedMinimumSize());
            var scale = row.Box.Size * transform.Scale / size;
            var position = transform * row.Box.Position;
            if (!b.Size.IsEqualApprox(size)) b.Size = size;
            if (!b.Scale.IsEqualApprox(scale)) b.Scale = scale;
            if (!b.Position.IsEqualApprox(position)) b.Position = position;
        }
    }
}
