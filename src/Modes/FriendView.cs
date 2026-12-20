using Godot;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using static SpireSelect.UiTheme;

namespace SpireSelect.Modes;

internal sealed class FriendView : SubmenuView
{
    private sealed record Entry(NJoinFriendButton Button, RichTextLabel Label)
    {
        public bool Active;
        public Rect2 Box;
    }

    private readonly Control panel, indicator;
    private readonly Container list;
    private readonly NJoinFriendRefreshButton refresh;
    private readonly Label heading, empty, refreshText;
    private readonly Restore entries = new();
    private Entry[] friends = [];
    private bool dirty = true, refreshHot;
    private float lanHeight;

    public FriendView(NJoinFriendScreen screen, bool zh) : base(screen, zh)
    {
        panel = screen.GetNode<Control>("Panel");
        list = panel.GetNode<Container>("MarginContainer/ButtonContainer");
        indicator = panel.GetNode<Control>("LoadingIndicator");
        empty = panel.GetNode<Label>("NoFriendsText");
        heading = screen.GetNode<Label>("TitleLabel");
        refresh = screen.GetNode<NJoinFriendRefreshButton>("RefreshButton");
        refreshText = refresh.GetNode<Label>("Label");
    }

    protected override int Count => friends.Length;
    private void Invalidate() => dirty = true;

    protected override void Mount()
    {
        restore.Geometry(panel);
        restore.Geometry(refresh);
        restore.Fade(list);
        restore.Fade(refresh);
        var color = panel.SelfModulate;
        restore.Remember(panel, () => panel.SelfModulate = color);
        // Fade the panel texture alone. Third-party direct-connect fields are siblings of the list.
        panel.SelfModulate = Colors.Transparent;
        panel.PivotOffset = Vector2.Zero;
        foreach (var label in new Control[] { heading, indicator, empty })
        {
            var filter = label.MouseFilter;
            restore.Remember(label, () => label.MouseFilter = filter);
            label.MouseFilter = Control.MouseFilterEnum.Ignore;
            restore.Fade(label);
        }
        list.ChildOrderChanged += Invalidate;
        list.SortChildren += Align;
        restore.Remember(list, () =>
        {
            list.ChildOrderChanged -= Invalidate;
            list.SortChildren -= Align;
            entries.Dispose();
            if (list.IsInsideTree()) list.QueueSort();
        });
    }

    protected override bool Prepare()
    {
        if (!dirty) return false;
        entries.Dispose();
        friends = list.GetChildren().Where(node => !node.IsQueuedForDeletion()).Cast<NJoinFriendButton>()
            .Select(button => new Entry(button, button.GetNode<RichTextLabel>("Text"))).ToArray();
        foreach (var friend in friends)
        {
            var button = friend.Button;
            entries.Geometry(button);
            var min = button.CustomMinimumSize;
            entries.Remember(button, () => button.CustomMinimumSize = min);
            button.CustomMinimumSize = Vector2.Zero;
        }
        dirty = false;
        return true;
    }

    protected override void Refresh(Vector2 mouse, bool resized, ref HashCode hash)
    {
        var lan = panel.GetNodeOrNull<Control>("MarginContainer/LanConnectJoinContainer");
        lanHeight = lan is { Visible: true } ? Math.Max(156, lan.GetCombinedMinimumSize().Y + 56) : 0;
        if (lanHeight > 300 || (Count > 0 && layout.Friend(0, lanHeight).Size.Y < 52))
            throw new InvalidOperationException("Friend controls exceed the available space");
        refreshHot = ModeLayout.Highlighted(layout.RefreshButton, mouse, directional, refresh.HasFocus(), refresh.IsEnabled);
        hash.Add(lanHeight);
        hash.Add(refreshHot);
        hash.Add(refresh.IsEnabled);
        hash.Add(indicator.Visible);
        hash.Add(empty.Visible);
        for (int i = 0; i < friends.Length; i++)
        {
            var friend = friends[i];
            var button = friend.Button;
            friend.Box = layout.Friend(i, lanHeight);
            friend.Active = ModeLayout.Highlighted(friend.Box, mouse, directional, button.HasFocus(), button.IsEnabled);
            hash.Add(friend.Active);
            hash.Add(button.IsEnabled);
            hash.Add(friend.Label.Text);
        }
    }

    protected override void AlignContent()
    {
        Place(refresh, layout.RefreshButton, Vector2.Zero);
        var area = layout.FriendPanel;
        var scale = Vector2.One * layout.Page.Scale;
        if (!panel.Scale.IsEqualApprox(scale)) panel.Scale = scale;
        if (!panel.Size.IsEqualApprox(area.Size)) panel.Size = area.Size;
        if (!panel.Position.IsEqualApprox(area.Position * scale)) panel.Position = area.Position * scale;
        if (dirty) return;
        var origin = area.Position + list.GetParent<Control>().Position + list.Position;
        foreach (var friend in friends)
        {
            var button = friend.Button;
            var pos = friend.Box.Position - origin;
            if (!button.Scale.IsEqualApprox(Vector2.One)) button.Scale = Vector2.One;
            if (!button.Size.IsEqualApprox(friend.Box.Size)) button.Size = friend.Box.Size;
            if (!button.Position.IsEqualApprox(pos)) button.Position = pos;
        }
    }

    protected override void PaintContent()
    {
        canvas.DrawSetTransform(new(layout.Left, 0));
        canvas.MenuHeader(zh, "// MULTIPLAYER", "多人模式", "Multiplayer", 320);
        canvas.DrawSetTransform(new(layout.Left, layout.Page.Top));
        if (zh)
        {
            canvas.DrawRect(new(87, 163, 45, 7), Ink);
            canvas.Text("JOIN FRIEND", 148, 166, 400, 23, theme.Label);
        }
        canvas.Text(heading.Text, 82, zh ? 242 : 220, 1040, 76, theme.Bold);
        var r = layout.RefreshButton;
        canvas.DrawSetTransform(Vector2.Zero);
        canvas.Cut(r, refreshHot ? Yellow : Bar, 16);
        var color = refreshHot ? Ink : refresh.IsEnabled ? Paper : Muted;
        canvas.DrawSetTransform(r.Position);
        canvas.DrawArc(new(47,45), 20.5f, Mathf.DegToRad(30), Mathf.DegToRad(310), 48, color, 4.5f, true);
        canvas.DrawColoredPolygon([new(54,34), new(68,39), new(66,23)], color);
        string action = indicator.Visible ? (zh ? "刷新中…" : "Refreshing…") : refreshText.Text;
        canvas.Text(action, 94, 45, 140, 30, theme.Bold, color);
        canvas.KeyHint(refresh.GetNodeOrNull<Control>("%HotkeyIcon"), 244, 24);
        canvas.DrawSetTransform(Vector2.Zero);
        var area = layout.FriendArea(lanHeight);
        if (lanHeight > 0)
        {
            var panelBox = layout.FriendPanel;
            canvas.Cut(new(panelBox.Position, new(panelBox.Size.X, lanHeight - 20)), Bar, 18);
            canvas.DrawRect(new(panelBox.Position, new(6, lanHeight - 20)), Yellow);
        }
        if (dirty) return;
        if (Count == 0)
        {
            canvas.Cut(area, new Color(Raised, .86f), 24);
            float mid = area.GetCenter().Y;
            canvas.DrawRect(new(area.GetCenter().X - 32, mid - 58, 64, 6), Yellow);
            string status = indicator.Visible ? (zh ? "正在查找好友…" : "Finding friends…") : empty.Text;
            canvas.Text(status, area.Position.X + 40, mid, area.Size.X - 80, 34, theme.Bold, Ink, HorizontalAlignment.Center);
        }
        foreach (var friend in friends)
        {
            var box = friend.Box;
            canvas.Cut(box, friend.Active ? Yellow : Raised, 15);
            canvas.DrawSetTransform(box.Position);
            float mid = box.Size.Y / 2, x = box.Size.X - 32;
            var ink = friend.Button.IsEnabled ? Ink : Muted;
            canvas.Text(friend.Label.GetParsedText().Trim(), 28, mid, x - 78, 27, theme.Bold, ink);
            canvas.DrawLine(new(x - 30, mid), new(x, mid), ink, 3);
            canvas.DrawPolyline([new(x - 11, mid - 11), new(x, mid), new(x - 11, mid + 11)], ink, 3, true);
            canvas.DrawSetTransform(Vector2.Zero);
        }
    }
}
