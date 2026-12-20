using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Screens.DailyRun;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;

namespace SpireSelect.Modes;

internal sealed partial class DailyView : SubmenuView
{
    private readonly record struct Effect(TextureRect Icon, RichTextLabel Text);
    private readonly LoadRunLobby? saved;
    private int connected;
    private readonly List<PartyMember> members = new(PartyMember.Capacity);
    private readonly NInvitePlayersButton? invite;
    private readonly Control? inviteHint;
    private ButtonState inviteState;
    private bool showInvite;
    private readonly System.Reflection.FieldInfo lobbyField = AccessTools.Field(typeof(NDailyRunScreen), "_lobby")
        ?? throw new MissingFieldException("Daily lobby");
    private readonly Control challenge, center, character, team, waiting, warning, board, day;
    private readonly Label? disclaimer;
    private readonly Label waitLabel, dayLabel, empty, noFriends;
    private readonly RichTextLabel? time;
    private readonly RichTextLabel date, fetching;
    private readonly NConfirmButton start;
    private readonly NBackButton unready;
    private readonly NGlobalRankTickbox global;
    private readonly VBoxContainer scores;
    private readonly Effect[] effects;
    private readonly List<DailyScore> rows = [];
    private readonly NButton[] arrows;
    private CollectionPortrait portrait = null!;
    private Control caption = null!;
    private CharacterModel? hero;
    private int ascension;
    private bool showTeam;
    private bool dirty = true;
    private NButton? hot;
    private Control.MouseFilterEnum unreadyFilter;
    private ButtonState startState, cancelState;
    private DailyLayout Page => new(layout);
    private bool GlobalEnabled => !fetching.Visible && global.IsVisibleInTree() && global.IsEnabled;
    protected override int Count => effects.Length;

    protected override Rect2 BackBox => back.IsEnabled ? layout.Back : new(-600, -600, 162, 70);

    public DailyView(NDailyRunScreen screen, bool zh) : this((NSubmenu)screen, zh) { }
    public DailyView(NDailyRunLoadScreen screen, bool zh) : this((NSubmenu)screen, zh) { }

    private DailyView(NSubmenu screen, bool zh) : base(screen, zh)
    {
        challenge = screen.GetNode<Control>("ChallengeContainer");
        center = challenge.GetNode<Control>("CenterContainer");
        character = center.GetNode<Control>("HBoxContainer/CharacterContainer");
        if (screen is NDailyRunLoadScreen)
        {
            saved = AccessTools.Field(typeof(NDailyRunLoadScreen), "_lobby")?.GetValue(screen) as LoadRunLobby
                ?? throw new InvalidOperationException("Missing daily load lobby");
            if (saved.Run.Players.Count is < 1 or > PartyMember.Capacity || saved.Run.DailyTime == null)
                throw new InvalidOperationException("Unsupported daily save");
            members = PartyMember.FromSave(saved);
            team = screen.GetNode<Control>("%RemotePlayerLoadContainer");
        }
        else
        {
            team = screen.GetNode<Control>("%RemotePlayerContainer");
            invite = team.GetNode<NInvitePlayersButton>("Container/InviteButtonContainer/InviteButton");
            inviteHint = invite.GetNodeOrNull<Control>("HotkeyIcon");
            disclaimer = screen.GetNode<Label>("%Disclaimer");
            time = screen.GetNode<RichTextLabel>("%TimeLeft");
        }
        waiting = screen.GetNode<Control>("%ReadyAndWaitingPanel");
        waitLabel = waiting.GetNode<Label>("WaitingForReady");
        warning = screen.GetNode<Control>("%ScoreWarning");
        date = screen.GetNode<RichTextLabel>("%Date");
        start = screen.GetNode<NConfirmButton>("%ConfirmButton");
        unready = screen.GetNode<NBackButton>("%UnreadyButton");
        effects = screen.GetNode<Control>("%ModifiersContainer").GetChildren().OfType<NDailyRunScreenModifier>()
            .Select(m => new Effect(m.GetNode<TextureRect>("Icon"), m.GetNode<RichTextLabel>("Description"))).ToArray();
        if (effects.Length != 3 || saved?.Run.Modifiers.Count > effects.Length) throw new InvalidOperationException("Unexpected modifier slots");
        board = screen.GetNode<NDailyRunLeaderboard>("%Leaderboards");
        scores = board.GetNodeOrNull<VBoxContainer>("%ScoreContainer") ?? board.GetNode<VBoxContainer>("%LeaderboardScoreContainer");
        fetching = board.GetNode<RichTextLabel>("%LoadingText");
        empty = board.GetNode<Label>("%NoScoresIndicator");
        noFriends = board.GetNode<Label>("%NoFriendsIndicator");
        global = board.GetNode<NGlobalRankTickbox>("%GlobalTickbox");
        day = board.GetNode<Control>("DayPaginator");
        dayLabel = day.GetNode<Label>("LabelContainer/Mask/Label");
        arrows = [day.GetNode<NButton>("LeftArrow"), day.GetNode<NButton>("RightArrow"),
            board.GetNode<NButton>("%LeftArrow"), board.GetNode<NButton>("%RightArrow")];
    }

    protected override void Mount()
    {
        // Tabular digits keep the heading stationary as the seconds change.
        timerFont.OpentypeFeatures = new() { [TextServerManager.GetPrimaryInterface().NameToTag("tnum")] = 1 };
        restore.Remember(canvas, timerFont.Dispose);
        portrait = new CollectionPortrait(canvas);
        restore.Remember(canvas, portrait.Dispose);
        // Keep the name and ascension above wide silhouettes without cropping the artwork.
        caption = new Control { Name = "DailyCaption", MouseFilter = Control.MouseFilterEnum.Ignore };
        canvas.AddChild(caption);
        caption.Draw += () =>
        {
            try { PaintCaption(); }
            catch (Exception e) { Fail(e); }
        };
        // InitializeDisplay resets Date.Modulate when the server time arrives or the day changes.
        var dateColor = date.SelfModulate;
        restore.Remember(date, () => date.SelfModulate = dateColor);
        date.SelfModulate = Colors.Transparent;
        foreach (var node in challenge.GetChildren().OfType<Control>())
            if (node != center && node != date) restore.Fade(node);
        foreach (var node in new Control[] { character, team, board, start, unready, waiting }) restore.Fade(node);
        foreach (var node in new Control[] { start, unready, warning, day, global }.Concat(arrows))
        {
            restore.Geometry(node);
            node.PivotOffset = Vector2.Zero;
        }
        // Transparent panels and old score rows must not intercept the repositioned controls.
        void InputBranch(Control node, bool enabled)
        {
            var original = node.MouseBehaviorRecursive;
            restore.Remember(node, () => node.MouseBehaviorRecursive = original);
            node.MouseBehaviorRecursive = enabled ? Control.MouseBehaviorRecursiveEnum.Enabled : Control.MouseBehaviorRecursiveEnum.Disabled;
        }
        foreach (var node in new Control[] { challenge, board, waiting }) InputBranch(node, false);
        foreach (var node in new Control[] { global, day, arrows[2], arrows[3] }) InputBranch(node, true);
        if (disclaimer != null)
        {
            restore.Fade(disclaimer);
            InputBranch(disclaimer, false);
        }
        if (invite != null)
        {
            restore.Geometry(invite);
            invite.PivotOffset = Vector2.Zero;
            InputBranch(invite, true);
        }
        unreadyFilter = unready.MouseFilter;
        restore.Remember(unready, () => unready.MouseFilter = unreadyFilter);
        scores.ChildOrderChanged += Invalidate;
        restore.Remember(scores, () => scores.ChildOrderChanged -= Invalidate);
    }

    private void Invalidate() => dirty = true;

    private Rect2 ArrowBox(int i) => i < 2 ? Page.DayArrow(i == 1) : Page.PageArrow(i == 3);

    private void ReadParty(StartRunLobby? lobby)
    {
        if (saved != null)
        {
            connected = PartyMember.RefreshSaved(members, saved.Players);
            return;
        }
        if (lobby == null || !showTeam || hero == null)
        {
            members.Clear();
            return;
        }
        PartyMember.RefreshLive(members, lobby);
    }

    protected override void Refresh(Vector2 mouse, bool resized, ref HashCode hash)
    {
        var lobby = saved == null && character.Visible ? lobbyField.GetValue(screen) as StartRunLobby : null;
        var nextHero = saved != null ? members[0].Character : lobby?.LocalPlayer.character;
        int nextAscension = saved?.Run.Ascension ?? lobby?.Ascension ?? 0;
        bool nextTeam = saved != null || team.Visible;
        if (resized || hero != nextHero || ascension != nextAscension || nextTeam != showTeam)
            caption.QueueRedraw();
        showTeam = nextTeam;
        hero = nextHero;
        ascension = nextAscension;
        if (lobby != null && lobby.Modifiers.Count > Count) throw new InvalidOperationException("Custom daily modifiers");
        portrait.Visible = hero != null && !showTeam;
        if (resized) portrait.SetBounds(Page.Portrait);
        if (hero != null && !showTeam) portrait.Show(hero);
        hash.Add(hero?.Id.Entry);
        hash.Add(ascension);
        hash.Add(showTeam);
        hash.Add(waiting.Visible);
        hash.Add(warning.Visible);
        hash.Add(date.Text);
        hash.Add(time?.Text);
        hash.Add(day.Visible);
        hash.Add(dayLabel.Text);
        hash.Add(day.HasFocus() && directional);
        hash.Add(global.IsTicked);
        hash.Add(fetching.Visible);
        hash.Add(fetching.Text);
        hash.Add(empty.Visible);
        hash.Add(noFriends.Visible);
        hash.Add(empty.Text);
        hash.Add(noFriends.Text);
        foreach (var effect in effects)
        {
            hash.Add(effect.Text.Text);
            hash.Add(effect.Icon.Texture);
        }
        if (dirty) { DailyScore.Read(scores, rows); dirty = false; }
        foreach (var row in rows) hash.Add(row);
        hot = null;
        bool Check(NButton button, Rect2 box)
        {
            if (!button.IsVisibleInTree() || !ModeLayout.Highlighted(box, mouse, directional, button.HasFocus(), button.IsEnabled)) return false;
            hot = button;
            return true;
        }
        bool canToggle = GlobalEnabled;
        hash.Add(canToggle);
        if (canToggle) Check(global, Page.Global);
        for (int i = 0; i < arrows.Length; i++)
        {
            hash.Add(arrows[i].Visible);
            hash.Add(arrows[i].IsEnabled);
            Check(arrows[i], ArrowBox(i));
        }
        float seconds = (float)screen.GetProcessDeltaTime();
        ReadParty(lobby);
        foreach (var member in members) hash.Add(member);
        if (invite != null)
        {
            showInvite = members.Count > 0 && invite.IsVisibleInTree();
            bool inviteHot = showInvite && Check(invite, Page.Invite(members.Count));
            inviteState = inviteState.Step(showInvite && invite.IsEnabled, inviteHot,
                showInvite && ButtonPatch.Pressed(invite), seconds, ButtonPatch.Motion);
            hash.Add(showInvite);
            hash.Add(invite.IsEnabled);
            hash.Add(inviteHint?.IsVisibleInTree());
            hash.Add(inviteState);
        }
        startState = startState.Step(start.IsEnabled, Check(start, Page.Start), ButtonPatch.Pressed(start), seconds, ButtonPatch.Motion);
        cancelState = cancelState.Step(unready.IsEnabled, Check(unready, Page.Unready), ButtonPatch.Pressed(unready), seconds, ButtonPatch.Motion);
        hash.Add(hot);
        hash.Add(start.IsEnabled);
        hash.Add(unready.IsEnabled);
        hash.Add(startState);
        hash.Add(cancelState);
    }

    protected override void AlignContent()
    {
        var page = Page;
        if (hero != null && !showTeam) portrait.Align(page.PortraitOrigin, .49f);
        void Fit(Control control, Rect2 box)
        {
            var local = control.GetParent<Control>().GetGlobalTransform().AffineInverse() * canvas.GetGlobalTransform();
            control.Position = local * box.Position;
            control.Scale = local.Scale * box.Size / control.Size.Max(Vector2.One);
        }
        if (showInvite && invite != null) Fit(invite, page.Invite(members.Count));
        Fit(day, page.Day);
        Fit(global, page.Global);
        for (int i = 0; i < arrows.Length; i++) Fit(arrows[i], ArrowBox(i));
        Fit(warning, page.Warning);
        if (start.IsEnabled) Place(start, page.Start, Vector2.Zero);
        // Back and cancel share a corner while the native slide-out is still playing.
        unready.MouseFilter = unready.IsEnabled ? unreadyFilter : Control.MouseFilterEnum.Ignore;
        if (unready.IsEnabled) Place(unready, page.Unready, Vector2.Zero);
    }
}
