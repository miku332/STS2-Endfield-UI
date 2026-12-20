using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.Blitz;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using MegaCrit.Sts2.Core.Nodes.Screens.Dread;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Saves;

namespace SpireSelect.Selection;

internal sealed partial class SelectionView : IDisposable
{
    private const string Info = "InfoPanel/VBoxContainer/";
    private const string Asc = "AscensionPanel/HBoxContainer/";
    private readonly NSubmenu screen;
    private readonly StartRunLobby lobby;
    private readonly NButton? help;
    private readonly string? encounters;
    private readonly string waitingText = string.Empty;
    private readonly bool sideParty, blitzGuest;
    private readonly Control animation, row, waiting, players;
    private readonly NButton back, confirm, unready;
    private readonly CharacterPanel? panel;
    private readonly DreadPanel? dread;

    private sealed record CharacterPanel(Control Info, Control Unlock, Label Title, RichTextLabel Description,
        Label Hp, Label Gold, RichTextLabel RelicTitle, RichTextLabel RelicText, TextureRect Relic,
        NAscensionPanel Ascension, RichTextLabel Difficulty, NButton Previous, NButton Next);

    private readonly NButton[] actions;
    private readonly Choice[] choices;
    private readonly Restore restore = new();
    private readonly Portrait portrait = new();
    private readonly Action<Exception> fail;
    private readonly bool zh = LocManager.Instance.Language == "zhs";
    private readonly Control paper, overlay;
    private readonly UiTheme theme = UiTheme.Shared;
    private readonly bool motion = SaveManager.Instance.PrefsSave.ScreenShakeOptionIndex != 0 &&
        System.Environment.GetEnvironmentVariable("SPIRESELECT_REDUCE_MOTION") != "1";
    private bool mounted, disposed, wasWaiting;
    private Choice? selected;
    private SelectionSurface surface;
    private float zoom, width, height, unit, spacing, start, fade = 1;
    private ButtonState backState, actionState;
    private int count, previousHash;
    private Vector2 bounds;

    private sealed record Choice(NCharacterSelectButton Button, TextureRect Icon, string Caption);

    public SelectionView(NSubmenu screen, StartRunLobby lobby, Action<Exception> fail)
    {
        this.screen = screen;
        this.lobby = lobby;
        this.fail = fail;
        T Bind<T>(string path) where T : Node =>
            screen.GetNodeOrNull<T>(path) ?? throw new InvalidOperationException(path);
        back = Bind<NButton>("BackButton");
        confirm = Bind<NButton>("ConfirmButton");
        unready = Bind<NButton>("UnreadyButton");
        if (screen is NDreadScreen fear)
        {
            animation = Bind<Control>("%AnimatedBg");
            dread = new DreadPanel(fear, lobby.NetService.Type != NetGameType.Singleplayer);
            help = Bind<NButton>("%DreadInfoButton");
            actions = [back, confirm, unready, help];
        }
        else
        {
            animation = Bind<Control>("AnimatedBg");
            panel = new(Bind<Control>("InfoPanel"), Bind<Control>("CharacterUnlockAnimationBackstop"),
                Bind<Label>(Info + "Name"), Bind<RichTextLabel>(Info + "DescriptionLabel"),
                Bind<Label>(Info + "HpGoldSpacer/HpGold/Hp/Label"), Bind<Label>(Info + "HpGoldSpacer/HpGold/Gold/Label"),
                Bind<RichTextLabel>(Info + "Relic/Name/RichTextLabel"), Bind<RichTextLabel>(Info + "Relic/Description"),
                Bind<TextureRect>(Info + "Relic/Icon"), Bind<NAscensionPanel>("AscensionPanel"),
                Bind<RichTextLabel>(Asc + "AscensionDescription/Description"), Bind<NButton>(Asc + "LeftArrowContainer/LeftArrow"),
                Bind<NButton>(Asc + "RightArrowContainer/RightArrow"));
            if (screen is NBlitzScreen)
            {
                help = Bind<NButton>("%BlitzInfoButton");
                encounters = ChallengeRules.ReadBlitz().Encounters;
                blitzGuest = lobby.NetService.Type == NetGameType.Client;
            }
            actions = help == null ? [back, confirm, unready, panel.Previous, panel.Next]
                : [back, confirm, unready, panel.Previous, panel.Next, help];
        }
        sideParty = help != null && lobby.NetService.Type != NetGameType.Singleplayer;
        if (sideParty) waitingText = Plain(Bind<RichTextLabel>("%WaitingForPlayers"));
        players = Bind<Control>("RemotePlayerContainer");
        if (help != null && players.Visible != sideParty)
            throw new InvalidOperationException("Unexpected challenge lobby layout");
        waiting = Bind<Control>("ReadyAndWaitingPanel");
        row = screen.GetNodeOrNull<HBoxContainer>("CharSelectButtons/ButtonContainer")
            ?? (help != null ? AccessTools.Field(screen.GetType(), "_charButtonContainer")?.GetValue(screen) as HBoxContainer : null)
            ?? throw new InvalidOperationException("Missing character row");
        if (!Bind<Control>("CharSelectButtons").IsAncestorOf(row))
            throw new InvalidOperationException("Unexpected character row location");
        choices = row.GetChildren().OfType<NCharacterSelectButton>().Select(b =>
            new Choice(b, b.GetNodeOrNull<TextureRect>("%Icon") ?? throw new InvalidOperationException("Icon"),
                b == dread?.RotationButton ? (zh ? "轮换" : "Rotate") :
                new LocString("characters", b.Character.CharacterSelectTitle).GetFormattedText())).ToArray();
        if (choices.Length == 0 || choices.Length != row.GetChildCount())
            throw new InvalidOperationException("Unexpected character list");
        paper = Layer("SpirePaper", PaintPaper);
        overlay = Layer("SpireSelection", PaintControls);
    }

    private Control Layer(string name, Action draw)
    {
        var layer = new Control { Name = name, MouseFilter = Control.MouseFilterEnum.Ignore };
        layer.Draw += () =>
        {
            if (disposed) return;
            try { draw(); }
            catch (Exception e) { fail(e); }
        };
        return layer;
    }

    private void Mount()
    {
        screen.AddChild(paper);
        screen.MoveChild(paper, 0);
        screen.AddChild(overlay);
        screen.MoveChild(overlay, (dread?.Chain ?? screen.GetNode<Control>("CharSelectButtons")).GetIndex());
        screen.TreeExiting += Dispose;
        HideOverlappingVersion();

        // Alpha preserves focus, shortcuts, hover tips and game-driven visibility.
        // AnimIn resets the panel's opacity, so fade its contents instead.
        foreach (var item in new Control[] { back, confirm, unready, waiting }) restore.Fade(item);
        foreach (var item in new Control[] { row, back, confirm, unready, waiting }) restore.Geometry(item);
        if (panel != null)
        {
            restore.Fade(panel.Info);
            restore.Fade(panel.Ascension.GetNode<Control>("Background"));
            restore.Fade(panel.Ascension.GetNode<Control>("HBoxContainer"));
            restore.Geometry(panel.Previous);
            restore.Geometry(panel.Next);
        }
        dread?.Mount(restore);
        foreach (var choice in choices)
        {
            var b = choice.Button;
            restore.Fade(b.GetNode<Control>("MarginContainer"));
            restore.Fade(b.GetNode<Control>("%Lock"));
            var icons = b.GetNode<Control>("%PlayerIconContainer");
            restore.Geometry(icons);
            icons.Position = new Vector2(2, -16);
        }
        if (help != null)
        {
            restore.Geometry(help);
            restore.Fade(help);
            foreach (var name in new[] { "BlitzPlaceholder", "%UnderConstruction" })
            {
                if (screen.GetNodeOrNull<Control>(name) is not { } decoration) continue;
                var visible = decoration.Visible;
                restore.Remember(decoration, () => decoration.Visible = visible);
                decoration.Hide();
            }
            // Some character mods wrap the original row in a clipping viewport.
            var panel = screen.GetNode("CharSelectButtons");
            for (Node node = row.GetParent(); node != panel; node = node.GetParent())
            {
                if (node is not Control { ClipContents: true } clipper) continue;
                restore.Remember(clipper, () => clipper.ClipContents = true);
                clipper.ClipContents = false;
            }
        }
        if (players.Visible) MountParty();
        mounted = true;
    }

    private void HideOverlappingVersion()
    {
        // ReleaseInfo is drawn above all submenus. Leave its visibility hotkey and mod warnings alone.
        var label = NGame.Instance?.MainMenu?.GetNodeOrNull<Label>("ReleaseInfo");
        if (label == null) return;
        var original = label.Modulate;
        void Sync()
        {
            if (GodotObject.IsInstanceValid(label))
                label.Modulate = screen.IsVisibleInTree() ? Colors.Transparent : original;
        }
        restore.Remember(label, () => label.Modulate = original);
        restore.Remember(screen, () => screen.VisibilityChanged -= Sync);
        screen.VisibilityChanged += Sync;
        Sync();
    }

    public void Update()
    {
        if (disposed) return;
        // Let the original screen play its unlock sequence before changing any layout.
        if (panel != null && (panel.Unlock.Visible || !panel.Info.Visible)) return;
        var choice = Array.Find(choices, x => x.Button.IsSelected && x.Button.Visible);
        if (choice == null || screen.Size.X < 1 || screen.Size.Y < 1) return;
        if (!mounted) Mount();
        var visible = 0;
        var hash = new HashCode();
        foreach (var c in choices)
        {
            if (!c.Button.Visible) continue;
            visible++;
            hash.Add(c.Button.IsLocked);
            hash.Add(c.Button.IsSelected);
            hash.Add(Over(c.Button));
            hash.Add(c.Button.RemoteSelectedPlayers.Count);
        }
        if (bounds != screen.Size || count != visible)
        {
            bounds = screen.Size;
            count = visible;
            zoom = Math.Min(bounds.X / 1920, bounds.Y / 1080);
            width = bounds.X / zoom;
            height = bounds.Y / zoom;
            surface = new SelectionSurface(width, height, zoom, sideParty);
            foreach (var layer in new[] { paper, overlay })
            {
                layer.Size = new Vector2(width, height);
                layer.Scale = Vector2.One * zoom;
                layer.QueueRedraw();
            }
            // Preserve the HBox order, including hidden random and extra mod characters.
            var natural = row.GetCombinedMinimumSize();
            if (natural.X < 1 || natural.Y < 1) { count = 0; return; }
            row.Size = natural;
            var span = Math.Min(width - 760, count * 128 - 14);
            row.Scale = new Vector2(span / natural.X, 148 / natural.Y) * zoom;
            start = (width - span) / 2;
            spacing = row.GetThemeConstant("separation") * row.Scale.X / zoom;
            unit = (span + spacing) / count;
        }
        if (choice != selected)
        {
            selected = choice;
            fade = motion ? 0 : 1;
            overlay.QueueRedraw();
        }
        if (fade < 1)
        {
            fade = Math.Min(1, fade + (float)screen.GetProcessDeltaTime() / .18f);
            overlay.QueueRedraw();
        }
        var y = surface.FooterTop;
        Place(row, start, y + 18.5f);
        AlignActions();
        if (panel != null)
        {
            Place(panel.Previous, 311, ContentTop + 786, 56, 56);
            Place(panel.Next, 565, ContentTop + 786, 56, 56);
            hash.Add(panel.Ascension.Ascension);
            hash.Add(panel.Ascension.Visible);
        }
        if (help != null)
        {
            var box = HelpBox;
            Place(help, box.Position.X, box.Position.Y, box.Size.X, box.Size.Y);
        }
        UpdateParty(ref hash);
        if (waiting.Visible)
        {
            var panel = surface.WaitingPanel;
            Place(waiting, panel.Position.X, panel.Position.Y, panel.Size.X, panel.Size.Y);
        }
        var origin = players.Visible ? surface.PartyPortraitOrigin : new Vector2(width - 553, ContentTop);
        float scale = players.Visible ? surface.PartyPortraitScale : 1;
        if (dread != null) UpdateDread(choice, origin, scale, ref hash);
        else portrait.Update(animation, choice.Button.Character.Id.Entry, origin * zoom, scale * zoom);

        var action = waiting.Visible ? unready : confirm;
        if (sideParty && wasWaiting != waiting.Visible)
        {
            wasWaiting = waiting.Visible;
            actionState = default;
        }
        float delta = (float)screen.GetProcessDeltaTime();
        backState = backState.Step(back.IsEnabled, Over(back), ButtonPatch.Pressed(back), delta, motion);
        actionState = actionState.Step(action.IsEnabled, Over(action), ButtonPatch.Pressed(action), delta, motion);
        hash.Add(backState);
        hash.Add(actionState);
        hash.Add(animation.GetChildCount());
        hash.Add(players.Visible);
        hash.Add(waiting.Visible);
        hash.Add(MegaCrit.Sts2.Core.Nodes.CommonUi.NControllerManager.Instance?.InputType);
        foreach (var button in actions)
        {
            hash.Add(button.Visible);
            hash.Add(button.IsEnabled);
            hash.Add(Over(button));
        }
        var key = hash.ToHashCode();
        if (key != previousHash) overlay.QueueRedraw();
        previousHash = key;
    }

    private Rect2 HelpBox => dread != null ? surface.DreadHelp : surface.BlitzHelp;
    private float ContentTop => (height - 1080) * .5f;

    private void AlignActions()
    {
        var box = surface.PartyAction;
        if (sideParty || dread != null)
        {
            // The native slide and hover tweens keep running on the invisible controls.
            back.Scale = confirm.Scale = unready.Scale = Vector2.One;
        }
        Place(back, 72, surface.FooterTop + 52, 164, 81);
        // Disabled controls still intercept mouse hits. Move the inactive one outside the page.
        Place(confirm, waiting.Visible ? width + 100 : box.Position.X, box.Position.Y, box.Size.X, box.Size.Y);
        Place(unready, waiting.Visible ? box.Position.X : width + 100, box.Position.Y, box.Size.X, box.Size.Y);
    }

    private void Place(Control control, float x, float y, float w = 0, float h = 0)
    {
        if (w > 0)
        {
            var size = new Vector2(w, h) * zoom;
            if (!control.Size.IsEqualApprox(size)) control.Size = size;
        }
        var target = screen.GetGlobalTransform() * (new Vector2(x, y) * zoom);
        if (!control.GlobalPosition.IsEqualApprox(target)) control.GlobalPosition = target;
    }

    private static bool Over(Control c) => c.HasFocus() ||
        (c.IsVisibleInTree() && new Rect2(Vector2.Zero, c.Size).HasPoint(c.GetLocalMousePosition()));

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        if (invite != null) RenderingServer.FramePreDraw -= AlignPartyControls;
        if (GodotObject.IsInstanceValid(screen)) screen.TreeExiting -= Dispose;
        restore.Dispose();
        foreach (var item in new[] { paper, overlay })
        {
            if (!GodotObject.IsInstanceValid(item)) continue;
            item.Visible = false;
            item.QueueFree();
        }
        portrait.Dispose();
    }
}
