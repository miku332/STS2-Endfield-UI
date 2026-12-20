using Godot;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using MegaCrit.Sts2.Core.Saves;

namespace SpireSelect.Modes;

internal sealed partial class ModeView : SubmenuView
{
    private enum Mode { Standard, Daily, Blitz, Dread, Custom, Host, Load, Abandon, Join, Lobby, LanHost }
    private sealed record Card(Mode Mode, NSubmenuButton Button, Label Title, RichTextLabel Description,
        TextureRect Portrait, TextureRect Lock)
    {
        public Rect2 Box;
    }

    private readonly HBoxContainer row;
    private readonly Restore controls = new();
    private Card[] cards = [];
    private bool dirty = true;
    private bool home => screen is NMultiplayerSubmenu;
    private bool extra => cards.Length > 0 && cards[^1].Mode is Mode.Lobby or Mode.LanHost;
    private int focus = -1;
    private float highlight;
    private readonly bool motion = SaveManager.Instance.PrefsSave.ScreenShakeOptionIndex != 0 &&
        System.Environment.GetEnvironmentVariable("SPIRESELECT_REDUCE_MOTION") != "1";

    public ModeView(NSubmenu screen, bool zh) : base(screen, zh)
    {
        row = screen.GetNode<HBoxContainer>("ButtonContainer");
    }

    protected override int Count => cards.Length - (extra ? 1 : 0);
    private void Invalidate() => dirty = true;

    protected override void Mount()
    {
        var scale = row.Scale;
        restore.Remember(row, () => row.Scale = scale);
        restore.Fade(row);
        row.ChildOrderChanged += Invalidate;
        row.SortChildren += Align;
        restore.Remember(row, () =>
        {
            row.ChildOrderChanged -= Invalidate;
            row.SortChildren -= Align;
            controls.Dispose();
            if (row.IsInsideTree()) row.QueueSort();
        });
    }

    // LAN can replace the save controls after opening. Keep the clickable clones and their handlers.
    protected override bool Prepare()
    {
        if (!dirty) return false;
        controls.Dispose();
        var next = new List<Card>();
        foreach (var child in row.GetChildren())
        {
            if (child is not NSubmenuButton button) throw new InvalidOperationException(child.Name.ToString());
            button.VisibilityChanged += Invalidate;
            controls.Remember(button, () => button.VisibilityChanged -= Invalidate);
            if (!button.Visible) continue;
            Mode mode = button.Name.ToString() switch
            {
                "StandardButton" => Mode.Standard, "DailyButton" => Mode.Daily,
                "BlitzButton" => Mode.Blitz, "DreadButton" => Mode.Dread, "CustomRunButton" => Mode.Custom,
                "HostButton" => Mode.Host, "JoinButton" => Mode.Join,
                "LoadButton" or "LanConnectSafeLoadButton" => Mode.Load,
                "AbandonButton" or "LanConnectSafeAbandonButton" => Mode.Abandon,
                "LanConnectLobbyEntryButton" => Mode.Lobby, "LanConnectHostButton" => Mode.LanHost,
                _ => throw new InvalidOperationException(button.Name.ToString())
            };
            var source = mode switch
            {
                Mode.Load or Mode.Abandon => row.GetNode<NSubmenuButton>(mode + "Button"),
                Mode.Lobby => row.GetNode<NSubmenuButton>("JoinButton"),
                Mode.LanHost => row.GetNode<NSubmenuButton>("StandardButton"),
                _ => button
            };
            var portrait = source.GetNode<TextureRect>("SubmenuPortrait");
            next.Add(new(mode, button, source.GetNode<Label>("Title"), source.GetNode<RichTextLabel>("Description"),
                portrait, portrait.GetNode<TextureRect>("Lock")));
            controls.Geometry(button);
            var min = button.CustomMinimumSize;
            controls.Remember(button, () => button.CustomMinimumSize = min);
            button.CustomMinimumSize = Vector2.Zero;
        }
        cards = next.OrderBy(c => c.Mode).ToArray();
        var modes = cards.Take(Count).Select(c => c.Mode).ToArray();
        bool known = home
            ? modes is [Mode.Host, Mode.Join] or [Mode.Load, Mode.Abandon, Mode.Join]
            : modes is [Mode.Standard, Mode.Daily, Mode.Blitz, Mode.Custom]
                or [Mode.Standard, Mode.Daily, Mode.Blitz, Mode.Dread, Mode.Custom];
        if (!known || (extra && (home ? cards[^1].Mode != Mode.Lobby : screen is not NMultiplayerHostSubmenu || cards[^1].Mode != Mode.LanHost)))
            throw new InvalidOperationException("Unknown menu arrangement");
        focus = -1;
        dirty = false;
        return true;
    }

    private Rect2 Bounds(int index, float progress) => cards[index].Mode switch
    {
        Mode.Lobby => layout.Lobby,
        Mode.LanHost => layout.LanHost,
        _ => home ? layout.HomeCard(index, progress, extra) : layout.Card(index, progress)
    };

    protected override void Refresh(Vector2 mouse, bool resized, ref HashCode hash)
    {
        if (resized)
            for (int i = 0; i < cards.Length; i++) cards[i].Box = Bounds(i, 0);
        bool modalOpen = NModalContainer.Instance?.OpenModal != null;
        int next = modalOpen ? focus : -1;
        for (int i = 0; i < cards.Length; i++)
        {
            var c = cards[i];
            if (!c.Button.Visible || c.Portrait.Texture == null) throw new InvalidOperationException(c.Mode.ToString());
            hash.Add(c.Button.IsEnabled);
            hash.Add(c.Title.Text);
            hash.Add(c.Description.Text);
            hash.Add(c.Portrait.Texture);
            if (!modalOpen && ModeLayout.Highlighted(c.Box, mouse, directional, c.Button.HasFocus(), c.Button.IsEnabled)) next = i;
        }
        if (next != focus)
        {
            focus = next;
            highlight = motion && focus >= 0 ? 0 : 1;
        }
        if (!modalOpen && focus >= 0 && highlight < 1)
            highlight = Math.Min(1, highlight + (float)screen.GetProcessDeltaTime() / .16f);
        hash.Add(focus);
        hash.Add(highlight);
        for (int i = 0; i < cards.Length; i++)
            cards[i].Box = Bounds(i, i == focus ? Mathf.SmoothStep(0, 1, highlight) : 0);
    }

    protected override void AlignContent()
    {
        if (dirty) return;
        if (!row.Scale.IsEqualApprox(Vector2.One)) row.Scale = Vector2.One;
        foreach (var card in cards) Place(card.Button, card.Box, row.Position);
    }
}
