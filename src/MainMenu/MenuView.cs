using Godot;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using MegaCrit.Sts2.Core.Saves;

namespace SpireSelect.MainMenu;

internal sealed partial class MenuView : IDisposable
{
    private enum Item { Resume, Abandon, Solo, Multi, Library, Timeline, Extra, Settings, Notes, Quit, Theme, Profile }
    private sealed record Entry(Item Id, NButton Button, string English)
    {
        public Rect2 Box;
        public string Caption => ((NMainMenuTextButton)Button).label!.Text;
    }

    private readonly NMainMenu menu;
    private readonly Control list;
    private Control? modSettings;
    private bool listChanged = true, unsupported;
    private readonly Entry[] standard;
    private readonly Label release, warning, profileTitle;
    private readonly Control notification;
    private Entry[] entries = [];
    private readonly RunPreview run;
    private readonly Restore restore = new();
    private readonly UiTheme theme = UiTheme.Shared;
    private readonly Control canvas;
    private readonly NButton themeButton;
    private readonly SceneTree tree;
    private MenuLayout layout;
    private Vector2 bounds;
    private Entry? focus;
    private float highlight;
    private int lastHash;
    private bool disposed, active, zh;
    private readonly Color releaseColor;
    private readonly ModStatus status;

    public MenuView(NMainMenu menu)
    {
        this.menu = menu;
        tree = menu.GetTree();
        T Bind<T>(string path) where T : Node =>
            menu.GetNodeOrNull<T>(path) ?? throw new InvalidOperationException(path);
        list = Bind<Control>("MainMenuTextButtons");
        notification = Bind<Control>("%TimelineNotificationDot");
        release = Bind<Label>("ReleaseInfo");
        releaseColor = release.SelfModulate;
        warning = Bind<Label>("ModdedWarning");
        status = new ModStatus(warning, Bind<Control>("%ModWarningContainer"), Bind<RichTextLabel>("%ModWarningLabel"));
        run = new RunPreview(menu.ContinueRunInfo);
        profileTitle = Bind<Label>("ChangeProfileButton/HBoxContainer/MarginContainer/VBoxContainer/Title");
        Entry Row(Item id, string name, string en) =>
            new(id, Bind<NMainMenuTextButton>("MainMenuTextButtons/" + name + "Button"), en);
        themeButton = new NButton
        {
            Name = "SpireTheme", FocusMode = Control.FocusModeEnum.All,
            MouseFilter = Control.MouseFilterEnum.Stop, MouseDefaultCursorShape = Control.CursorShape.PointingHand
        };
        standard = [
            Row(Item.Resume, "Continue", "CONTINUE"),
            Row(Item.Abandon, "AbandonRun", "ABANDON RUN"),
            Row(Item.Solo, "Singleplayer", "SINGLEPLAYER"),
            Row(Item.Multi, "Multiplayer", "MULTIPLAYER"),
            Row(Item.Library, "Compendium", "COMPENDIUM"),
            Row(Item.Timeline, "Timeline", "TIMELINE"),
            Row(Item.Settings, "Settings", "SETTINGS"),
            new(Item.Notes, Bind<NPatchNotesButton>("PatchNotesButton"), "PATCH NOTES"),
            Row(Item.Quit, "Quit", "QUIT"),
            new(Item.Theme, themeButton, "THEME"),
            new(Item.Profile, Bind<NOpenProfileScreenButton>("ChangeProfileButton"), "PROFILE")
        ];
        canvas = new Control { Name = "SpireMenu", MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
    }

    public void Attach()
    {
        // Keep mod warnings, blur, patch notes, submenus and dialogs above our opaque canvas.
        menu.AddChild(canvas);
        menu.MoveChild(canvas, warning.GetIndex());
        // Keep the fourth tool out of the native list and third-party menu scrollers.
        canvas.AddChild(themeButton);
        themeButton.Released += ToggleTheme;
        canvas.Draw += Paint;
        menu.TreeExiting += Dispose;
        tree.ProcessFrame += Update;
        list.VisibilityChanged += Update;
        list.ChildOrderChanged += OnListChanged;
        if (list is Container container) container.SortChildren += Update;
        RenderingServer.FramePreDraw += AlignControls;
        Update();
    }

    private bool ThemeAvailable => active && !disposed && list.IsVisibleInTree() &&
        !menu.SubmenuStack.SubmenusOpen && !menu.PatchNotesScreen.IsOpen && NModalContainer.Instance?.OpenModal == null;

    private void ToggleTheme(NClickableControl _)
    {
        if (!ThemeAvailable) return;
        ThemePreference.Toggle();
        canvas.QueueRedraw();
    }

    private void OnListChanged() => listChanged = true;

    private void ReadButtons()
    {
        Deactivate();
        listChanged = false;
        var children = list.GetChildren().OfType<Control>().ToArray();
        var extra = children.Where(c => !standard.Any(e => e.Button == c)).ToArray();
        unsupported = standard.Any(e => e.Button is NMainMenuTextButton && !children.Contains(e.Button))
            || extra.Length > MenuLayout.MaxExtraButtons
            || extra.Any(c => c is not NMainMenuTextButton { label: not null });
        if (unsupported)
        {
            GD.PushWarning($"[Endfield-UI] Original menu retained: unsupported buttons in {list.GetType().Name} ({children.Length} controls)");
            return;
        }
        var added = extra.Cast<NMainMenuTextButton>().Select(b => new Entry(Item.Extra, b,
            b.Name == "ModConfigButton" ? "MOD CONFIGURATION" : ""));
        entries = [.. standard.Where(e => e.Id < Item.Settings), .. added, .. standard.Where(e => e.Id >= Item.Settings)];
        GD.Print($"[Endfield-UI] Main menu bound: {list.GetType().Name}, {extra.Length} extra button(s)");
    }

    private void Activate()
    {
        active = true;
        if (list is not Container)
        {
            restore.Geometry(list);
            var clip = list.ClipContents;
            restore.Remember(list, () => list.ClipContents = clip);
        }
        modSettings = menu.GetNodeOrNull<Control>("RitsuLibMainMenuModSettings");
        if (modSettings != null) restore.Geometry(modSettings);
        // The scroller can draw the native preview above the menu as a top-level control.
        if (menu.ContinueRunInfo.TopLevel) restore.Fade(menu.ContinueRunInfo.GetNode<Control>("MarginContainer"));
        restore.Remember(release, () => release.SelfModulate = releaseColor);
        release.SelfModulate = Colors.Transparent;
        status.Activate(restore);
        var quit = standard.Single(e => e.Id == Item.Quit).Button;
        var oldRight = quit.FocusNeighborRight;
        restore.Remember(quit, () => quit.FocusNeighborRight = oldRight);
        quit.FocusNeighborRight = themeButton.GetPath();
        themeButton.FocusNeighborLeft = quit.GetPath();
        foreach (var e in entries)
        {
            restore.Geometry(e.Button);
            var min = e.Button.CustomMinimumSize;
            restore.Remember(e.Button, () => e.Button.CustomMinimumSize = min);
            e.Button.CustomMinimumSize = Vector2.Zero;
        }
        foreach (var path in new[] { "ButtonReticleLeft", "ButtonReticleRight", "MainMenuTextButtons" })
        {
            var node = menu.GetNode<Control>(path);
            var mouse = node.MouseFilter;
            restore.Remember(node, () => node.MouseFilter = mouse);
            node.MouseFilter = Control.MouseFilterEnum.Ignore;
        }
        canvas.Visible = true;
        bounds = Vector2.Zero;
        focus = null;
        canvas.QueueRedraw();
    }

    private void Deactivate()
    {
        if (!active) return;
        active = false;
        themeButton.Disable();
        canvas.Visible = false;
        restore.Dispose();
        if (list is Container container && container.IsInsideTree()) container.QueueSort();
    }

    private void Update()
    {
        if (disposed) return;
        try
        {
            if (listChanged) ReadButtons();
            if (unsupported) return;
            var language = LocManager.Instance?.Language;
            if (!list.IsVisibleInTree() || menu.SubmenuStack.SubmenusOpen || language is not ("zhs" or "eng")
                || menu.Size.X < 1 || menu.Size.Y < 1)
            {
                Deactivate();
                return;
            }
            zh = language == "zhs";
            if (!active) Activate();
            Refresh();
        }
        catch (Exception error) { Fail(error); }
    }

    private void Refresh()
    {
        if (bounds != menu.Size)
        {
            bounds = menu.Size;
            layout = new MenuLayout(bounds.X, bounds.Y);
            canvas.Scale = Vector2.One * layout.Scale;
            canvas.Size = new(layout.Width, layout.Height);
            status.Resize(layout);
        }
        else if (status.Expanded) status.UpdatePopup(layout);

        var count = 0;
        foreach (var e in entries)
            if (e.Id < Item.Settings && e.Button.Visible) count++;
        int row = 0;
        Entry? next = null;
        var directional = NControllerManager.Instance?.IsUsingDirectionalNavigation == true;
        var pointer = canvas.GetLocalMousePosition();
        bool modalOpen = NModalContainer.Instance?.OpenModal != null;
        var hash = new HashCode();
        hash.Add(menu.Size);
        hash.Add(zh);
        themeButton.SetEnabled(ThemeAvailable);
        hash.Add(ThemePreference.IsLight);
        hash.Add(notification.Visible);
        hash.Add(profileTitle.Text);
        hash.Add(warning.Visible);
        hash.Add(warning.Text);
        hash.Add(status.Expanded);
        hash.Add(release.Visible);
        hash.Add(release.Text);
        hash.Add(NControllerManager.Instance?.InputType);
        foreach (var e in entries)
        {
            var button = e.Button;
            hash.Add(button.Visible);
            if (!button.Visible) continue;
            e.Box = e.Id switch
            {
                Item.Profile => layout.Profile,
                Item.Settings => layout.Tool(0),
                Item.Notes => layout.Tool(1),
                Item.Quit => layout.Tool(2),
                Item.Theme => layout.Tool(3),
                _ => layout.Row(row++, count)
            };
            Place(e);
            hash.Add(button.IsEnabled);
            if (button is NMainMenuTextButton) hash.Add(e.Caption);
            // Keep the current run preview behind the confirmation while input belongs to the modal.
            if (modalOpen ? e == focus : button.IsEnabled && MenuLayout.IsHighlighted(e.Box, pointer, directional, button.HasFocus()))
                next = e;
        }
        if (focus != next)
        {
            highlight = next == null ? 1 : 0;
            focus = next;
            canvas.QueueRedraw();
        }
        if (!modalOpen && highlight < 1)
        {
            highlight = SaveManager.Instance.PrefsSave.ScreenShakeOptionIndex == 0 ||
                System.Environment.GetEnvironmentVariable("SPIRESELECT_REDUCE_MOTION") == "1"
                ? 1 : Math.Min(1, highlight + (float)menu.GetProcessDeltaTime() / .16f);
            canvas.QueueRedraw();
        }
        var key = hash.ToHashCode();
        if (key != lastHash) canvas.QueueRedraw();
        lastHash = key;
    }

    private void Place(Entry entry)
    {
        var button = entry.Button;
        var box = entry.Id == Item.Theme ? entry.Box :
            layout.ButtonBounds(entry.Box, button.GetParent() == list ? list.Position : Vector2.Zero);
        if (button is NMainMenuTextButton && !button.Scale.IsEqualApprox(Vector2.One)) button.Scale = Vector2.One;
        if (!button.Size.IsEqualApprox(box.Size)) button.Size = box.Size;
        if (!button.Position.IsEqualApprox(box.Position)) button.Position = box.Position;
    }

    // RitsuLib can reposition buttons after ProcessFrame, including during focus tweens.
    // Keep its input handlers and align the native hit areas after layout has settled.
    private void AlignControls()
    {
        if (!active || disposed || listChanged) return;
        try
        {
            if (list is not Container)
            {
                if (list.ClipContents) list.ClipContents = false;
                if (!list.Position.IsZeroApprox()) list.Position = Vector2.Zero;
                if (!list.Size.IsEqualApprox(menu.Size)) list.Size = menu.Size;
                foreach (var entry in entries)
                    if (entry.Button.Visible && entry.Button is NMainMenuTextButton) Place(entry);
            }
            if (modSettings != null && GodotObject.IsInstanceValid(modSettings) && modSettings.Visible)
            {
                var position = layout.ModSettings.Position * layout.Scale;
                if (!modSettings.Position.IsEqualApprox(position)) modSettings.Position = position;
                var scale = layout.ModSettings.Size * (layout.Scale / 64);
                if (!modSettings.Scale.IsEqualApprox(scale)) modSettings.Scale = scale;
            }
        }
        catch (Exception error) { Fail(error); }
    }

    private void Fail(Exception error)
    {
        GD.PushWarning($"[Endfield-UI] Restoring main menu: {error.GetType().Name}");
        Dispose();
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        tree.ProcessFrame -= Update;
        menu.TreeExiting -= Dispose;
        list.VisibilityChanged -= Update;
        list.ChildOrderChanged -= OnListChanged;
        if (list is Container container) container.SortChildren -= Update;
        RenderingServer.FramePreDraw -= AlignControls;
        Deactivate();
        themeButton.Released -= ToggleTheme;
        canvas.QueueFree();
    }
}
