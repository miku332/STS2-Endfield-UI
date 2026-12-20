using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using MegaCrit.Sts2.Core.Nodes.Screens.CustomRun;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;

namespace SpireSelect.Modes;

internal sealed partial class CustomView : CustomScreen
{
    private sealed record Hero(NCharacterSelectButton Button, TextureRect Icon, string Name);
    private readonly Control characterPanel, buttons;
    private readonly Hero[] heroes;
    private readonly NAscensionPanel ascension;
    private readonly NButton previous, next;
    private readonly RichTextLabel difficulty;
    private readonly NCustomGameModeDropdown mode;
    private readonly Control anchor, popup, modifierHint;
    private readonly VBoxContainer items;
    private readonly LineEdit seed;
    private readonly NCustomRunRandomizeButton random;
    private readonly Label disclaimer, modeName;
    private Control menu = null!;
    private Hero? hero;
    private Control? hot;
    private bool levelInfo;
    private int rowsHash;
    private ButtonState randomState, startState;
    public static bool Supports(NetGameType type) => type is NetGameType.Singleplayer or NetGameType.Host or NetGameType.Client;

    public CustomView(NCustomRunScreen screen, bool zh) : base(screen, zh)
    {
        // BaseLib can reparent the row after the game has initialized its buttons.
        characterPanel = screen.GetNodeOrNull<Control>("LeftContainer/CharSelectButtons")
            ?? throw new InvalidOperationException("Missing custom character panel");
        buttons = AccessTools.Field(typeof(NCustomRunScreen), "_charButtonContainer")?.GetValue(screen) as Control
            ?? throw new InvalidOperationException("Missing custom character row");
        if (!GodotObject.IsInstanceValid(buttons) || !characterPanel.IsAncestorOf(buttons))
            throw new InvalidOperationException("Unexpected custom character row location");
        heroes = buttons.GetChildren().OfType<NCharacterSelectButton>().Where(b => !b.IsQueuedForDeletion())
            .Select(b => new Hero(b, b.GetNode<TextureRect>("%Icon"),
                new LocString("characters", b.Character.CharacterSelectTitle).GetFormattedText())).ToArray();
        ascension = screen.GetNode<NAscensionPanel>("%AscensionPanel");
        const string path = "HBoxContainer/";
        difficulty = ascension.GetNode<RichTextLabel>(path + "AscensionDescription/Description");
        previous = ascension.GetNode<NButton>(path + "LeftArrowContainer/LeftArrow");
        next = ascension.GetNode<NButton>(path + "RightArrowContainer/RightArrow");
        mode = screen.GetNode<NCustomGameModeDropdown>("%GameModeDropdown");
        anchor = screen.GetNode<Control>("%GameModeDropdownContainer");
        modeName = mode.GetNode<Label>("Container/CurrentOption/Label");
        popup = mode.GetNode<Control>("Container/DropdownContainer");
        items = popup.GetNode<VBoxContainer>("VBoxContainer");
        seed = screen.GetNode<LineEdit>("%SeedInput");
        random = screen.GetNode<NCustomRunRandomizeButton>("%CustomRunRandomizeButton");
        disclaimer = screen.GetNode<Label>("%Disclaimer");
        modifierHint = screen.GetNode<Control>("%ModifiersHotkeyIcon");
        var team = screen.GetNode<Control>("%RemotePlayerContainer");
        if (screen.Lobby.NetService.Type != NetGameType.Singleplayer)
            party = new CustomParty(screen, team);
        if (heroes.Length is < 1 or > 10 || (party == null && team.Visible))
            throw new InvalidOperationException("Unsupported custom run layout");
    }

    protected override void Mount()
    {
        MountCommon(PaintCaption);
        menu = Layer(canvas, "CustomModes", PaintMenu);
        var left = screen.GetNode<Control>("LeftContainer");
        foreach (var node in new Control[] { disclaimer, left.GetNode<Control>("CustomModeTitle"),
            characterPanel, ascension.GetNode<Control>("Background"),
            ascension.GetNode<Control>("HBoxContainer"), seed.GetParent().GetNode<Control>("SeedLabel"),
            mode.GetNode<Control>("Container"), mode.GetNode<Control>("SelectionReticle") })
            restore.Fade(node);
        // AlignContent fits every button on one row. A narrower viewport would still
        // clip mouse hits outside its old rectangle, even with the artwork faded.
        for (Node node = buttons; node != characterPanel; node = node.GetParent())
        {
            if (node is not Control { ClipContents: true } clipper) continue;
            restore.Remember(clipper, () => clipper.ClipContents = true);
            clipper.ClipContents = false;
        }
        IgnorePanels(left);
        IgnorePanels(disclaimer);
        foreach (var node in new Control[] { previous, next, mode, anchor, seed, random }
            .Concat(heroes.Select(h => h.Button)))
        {
            restore.Geometry(node);
            node.PivotOffset = Vector2.Zero;
        }
        restore.Geometry(popup);
        party?.Mount(restore);
        if (Guest) restore.Fade(seed);
        else StyleSeed();
    }

    private void StyleSeed()
    {
        // Keep the real LineEdit, including its caret, selection, IME and virtual keyboard.
        var field = new StyleBoxFlat { BgColor = UiTheme.Raised, ContentMarginLeft = 20, ContentMarginRight = 20 };
        foreach (string key in new[] { "normal", "focus" })
        {
            var old = seed.HasThemeStyleboxOverride(key) ? seed.GetThemeStylebox(key) : null;
            restore.Remember(seed, () =>
            {
                if (old != null) seed.AddThemeStyleboxOverride(key, old);
                else seed.RemoveThemeStyleboxOverride(key);
            });
            seed.AddThemeStyleboxOverride(key, key == "normal" ? field : new StyleBoxEmpty());
        }
        foreach (string key in new[] { "font_color", "font_placeholder_color", "caret_color", "font_outline_color" })
        {
            bool had = seed.HasThemeColorOverride(key);
            var old = seed.GetThemeColor(key);
            restore.Remember(seed, () =>
            {
                if (had) seed.AddThemeColorOverride(key, old);
                else seed.RemoveThemeColorOverride(key);
            });
            seed.AddThemeColorOverride(key, key switch
            {
                "font_placeholder_color" => UiTheme.Muted,
                "font_outline_color" => Colors.Transparent,
                _ => UiTheme.Ink
            });
        }
        var font = seed.HasThemeFontOverride("font") ? seed.GetThemeFont("font") : null;
        restore.Remember(seed, () =>
        {
            if (font != null) seed.AddThemeFontOverride("font", font);
            else seed.RemoveThemeFontOverride("font");
        });
        seed.AddThemeFontOverride("font", theme.Body);
    }

    protected override void Refresh(Vector2 mouse, bool resized, ref HashCode hash)
    {
        if (resized) ResizeCommon(party != null);
        var current = Array.Find(heroes, h => h.Button.IsSelected && h.Button.Visible);
        if (hero != current)
        {
            hero = current;
            portrait.Visible = hero != null;
            if (hero != null) portrait.Show(hero.Button.Character);
            caption.QueueRedraw();
        }
        hash.Add(hero);
        hash.Add(portrait.Empty);
        hash.Add(ascension.Visible);
        hash.Add(ascension.Ascension);
        hash.Add(difficulty.Text);
        hash.Add(seed.HasFocus());
        if (Guest) hash.Add(seed.Text);
        hash.Add(mode.Visible);
        hash.Add(modeName.Text);
        hash.Add(popup.Visible);
        hash.Add(directional);
        hash.Add(modifierHint.Visible);
        bool open = popup.IsVisibleInTree();
        menu.Visible = open;
        if (open) menu.QueueRedraw();
        hot = null;
        bool Check(NClickableControl control, Rect2 box)
        {
            bool active = !open && control.IsVisibleInTree() && ModeLayout.Highlighted(box, mouse, directional,
                control.HasFocus(), control.IsEnabled);
            if (active) hot = control;
            return active;
        }
        levelInfo = !open && (directional ? previous.HasFocus() || next.HasFocus() : Page.Level.HasPoint(mouse));
        hash.Add(levelInfo);
        int count = heroes.Count(h => h.Button.Visible), index = 0;
        foreach (var h in heroes)
        {
            hash.Add(h.Button.Visible);
            hash.Add(h.Button.IsLocked);
            if (h.Button.Visible) Check(h.Button, Page.Hero(index++, count));
        }
        Check(previous, Page.Arrow(false));
        Check(next, Page.Arrow(true));
        Check(mode, Page.Mode);
        var seconds = (float)screen.GetProcessDeltaTime();
        randomState = randomState.Step(random.IsEnabled, Check(random, Page.Random), ButtonPatch.Pressed(random), seconds, ButtonPatch.Motion);
        startState = startState.Step(start.IsEnabled, Check(start, Page.Start), ButtonPatch.Pressed(start), seconds, ButtonPatch.Motion);
        party?.Refresh(Page, mouse, directional, seconds, ref hash);
        hash.Add(randomState);
        hash.Add(startState);
        hash.Add(start.IsEnabled);
        hash.Add(random.IsEnabled);
        hash.Add(previous.Visible);
        hash.Add(next.Visible);
        var rowState = new HashCode();
        bool hitList = directional || Page.List.HasPoint(mouse);
        selected.Clear();
        foreach (var effect in effects)
        {
            var button = effect.Button;
            if (button.IsTicked) selected.Add(effect);
            rowState.Add(button.IsTicked);
            rowState.Add(button.IsEnabled);
            if (hitList) Check(button, Area(button));
        }
        hash.Add(hot);
        hash.Add(rowState.ToHashCode());
        rowState.Add(hot);
        int key = rowState.ToHashCode();
        if (key != rowsHash || resized) rows.QueueRedraw();
        rowsHash = key;
    }

    private Rect2 Area(Control node) => canvas.GetGlobalTransform().AffineInverse() * node.GetGlobalTransform() *
        new Rect2(Vector2.Zero, node.Size);

    protected override void AlignContent()
    {
        // HBox sorting, button tweens and the dropdown positioner can all run after input.
        // Align the stock hit areas once more immediately before rendering.
        if (party != null)
        {
            if (party.ShowInvite) Fit(party.Invite, Page.Invite);
            if (party.Unready.IsEnabled) Place(party.Unready, Page.Unready, Vector2.Zero);
        }
        if (hero != null) portrait.Align(party == null ? new(550, -6) : new(166, -6), .47f);
        int count = heroes.Count(h => h.Button.Visible), i = 0;
        foreach (var h in heroes)
            if (h.Button.Visible) Fit(h.Button, Page.Hero(i++, count));
        Fit(previous, Page.Arrow(false));
        Fit(next, Page.Arrow(true));
        Fit(anchor, Page.Mode);
        Fit(mode, Page.Mode);
        var above = new Vector2(0, -popup.Size.Y);
        if (!popup.Position.IsEqualApprox(above)) popup.Position = above;
        // The seed normally shares an HBox with the selector. Give the editable text
        // its real width instead of stretching the font and caret with that HBox.
        if (!seed.Size.IsEqualApprox(Page.Seed.Size)) seed.Size = Page.Seed.Size;
        Fit(seed, Page.Seed);
        Fit(random, Page.Random);
        Fit(scroll.Scrollbar, Page.Track);
        Place(start, Page.Start, Vector2.Zero);
    }
}
