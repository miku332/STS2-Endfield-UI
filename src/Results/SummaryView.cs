using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.GameOverScreen;
using static SpireSelect.Results.SummaryLayout;
using static SpireSelect.UiTheme;

namespace SpireSelect.Results;

internal sealed partial class ResultView
{
    private sealed record ScoreRow(NScoreLine Node, Texture2D Icon, string Name, string Count, string Gain);
    private sealed record Medal(NBadge Node, Texture2D Frame, Texture2D Icon, string Title, SummaryPaint.Span[] Description);
    private sealed record Find(NDiscoveredItem Node, Texture2D Icon, Label Count);

    public void AttachSummary(NGameOverScreen screen, int score)
    {
        var ui = screen.GetNode<Control>("%Ui");
        var banner = screen.GetNode<Control>("%Banner");
        var title = banner.GetNode<Label>("Label").Text;
        var summary = screen.GetNode<NRunSummary>("%RunSummaryContainer");
        var lines = screen.GetNode<GridContainer>("%ScoreLineContainer");
        var badges = screen.GetNode<Control>("%BadgeContainer");
        var discoveries = summary.GetNode<Control>("%DiscoveredContents");
        var bar = screen.GetNode<Control>("%ScoreBar");
        var fill = screen.GetNode<Control>("%ScoreFg");
        var value = screen.GetNode<Label>("%ScoreProgress");
        var remaining = screen.GetNode<Label>("%UnlocksRemaining");
        var unlocked = screen.GetNode<Label>("%UnlockText");
        var menu = screen.GetNode<NReturnToMainMenuButton>("%MainMenuButton");
        var daily = screen.GetNode<NGameOverContinueButton>("%LeaderboardButton");
        var leaderboard = screen.GetNode<Control>("%DailyRunLeaderboard");
        if (string.IsNullOrWhiteSpace(title) || leaderboard.Visible || !summary.Visible) return;
        var rows = new List<ScoreRow>();
        var medals = new List<Medal>();
        var finds = new List<Find>();
        var visible = new List<Find>();
        foreach (var item in discoveries.GetChildren().OfType<NDiscoveredItem>())
        {
            finds.Add(new(item, Texture(item, "HBoxContainer/DiscoveryIcon"), item.GetNode<Label>("%Label")));
            undo.Geometry(item);
        }

        var backdrop = screen.GetNode<ColorRect>("%SummaryBackstop");
        var color = backdrop.Color;
        undo.Remember(backdrop, () => backdrop.Color = color);
        backdrop.Color = Colors.Transparent;
        var shade = Shade(screen.GetNode<ColorRect>("%Backstop"));
        if (shade != null) shade.Modulate = Colors.White;
        var veil = Add(backdrop, new TextureRect
        {
            Name = "SpireSummaryShade", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            Texture = new GradientTexture2D
            {
                Width = 512, Height = 4, FillTo = Vector2.Right,
                Gradient = new Gradient
                {
                    Offsets = [0, .16f, .23f, .77f, .84f, 1],
                    Colors = [new("0b0c0d40"), new("0b0c0d62"), new("0b0c0de0"),
                        new("0b0c0de0"), new("0b0c0d62"), new("0b0c0d40")]
                }
            }
        });
        veil.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        // The original containers still lay out their children. Their invisible decorations
        // must not intercept the relocated badges or discovery buttons.
        IgnoreDecorations(bar);
        IgnoreDecorations(summary.GetNode<Control>("%DiscoveryContainer"));
        undo.Fade(summary);
        undo.Remember(banner, banner.Show);
        banner.Hide();
        var sheet = Add(ui, new Control { Name = "SpireRunSummary", Size = SheetSize, Scale = Vector2.One * Zoom });
        SummaryButton(menu);
        SummaryButton(daily);

        // Read the game's progressively created rows. Never run the score or reward routines again.
        void Collect()
        {
            if (lines.GetChildCount() > 5 || badges.GetChildCount() > 24)
                throw new InvalidOperationException("Unknown summary size");
            while (rows.Count < lines.GetChildCount())
            {
                var row = lines.GetChild<NScoreLine>(rows.Count);
                var (name, amount) = SplitLine(row.GetNode<Label>("%Label").Text);
                rows.Add(new(row, Texture(row, "%Icon"), name, amount, row.GetNode<Label>("%Score").Text));
            }
            while (medals.Count < badges.GetChildCount())
            {
                var node = badges.GetChild<NBadge>(medals.Count);
                string Read(string field) => (AccessTools.Field(typeof(NBadge), field)?.GetValue(node) as LocString)
                    ?.GetFormattedText() ?? throw new InvalidOperationException("Missing badge " + field);
                medals.Add(new(node, Texture(node, "%BadgeHolder"), Texture(node, "%Icon"),
                    Read("_title"), SummaryPaint.Description(Read("_description"))));
                undo.Geometry(node);
            }
            visible.Clear();
            foreach (var find in finds)
                if (find.Node.Visible) visible.Add(find);
        }

        bool Done() => menu.Visible || daily.Visible;
        void Draw()
        {
            SummaryPaint.Sheet(sheet, zh, won, title, score);
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                SummaryPaint.Row(sheet, i, rows.Count, row.Icon, row.Name, row.Count, row.Gain, row.Node.Modulate.A);
            }
            for (int i = 0; i < medals.Count; i++)
            {
                var m = medals[i];
                SummaryPaint.Medal(sheet, Badge(i, medals.Count), medals.Count, m.Frame, m.Icon, m.Title,
                    m.Description, m.Node.Modulate.A, ButtonPatch.Focused(m.Node));
            }
            if (medals.Count == 0 && Done())
                sheet.Text(zh ? "本局未获得徽章" : "No badges earned", Right, 319, Column, 22, Shared.Body, Chip);
            if (visible.Count > 0)
            {
                SummaryPaint.Heading(sheet, Right, 611, Column, zh, "本局发现", "DISCOVERIES");
                for (int i = 0; i < visible.Count; i++)
                {
                    var d = visible[i];
                    SummaryPaint.Discovery(sheet, Discovery(i, visible.Count), d.Icon, d.Count.Text,
                        d.Node.Modulate.A, ButtonPatch.Focused(d.Node));
                }
            }
            if (bar.Modulate.A > 0)
                SummaryPaint.Progress(sheet, zh, remaining.Text, value.Text, fill.Scale.X,
                    unlocked.Modulate.A > 0 ? unlocked.Text : "");
        }

        // Use native buttons for hover tips and controller focus. Container sorts and entrance
        // tweens can move their hit regions, so align them after the controls become visible.
        int focus = -1;
        bool finished = false;
        void Update()
        {
            if (!finished) Collect();
            var origin = Origin(ui.Size);
            if (sheet.Position != origin) sheet.Position = origin;
            int next = -1;
            for (int i = 0; i < medals.Count; i++)
            {
                var node = medals[i].Node;
                Align(node, sheet, Badge(i, medals.Count));
                if (ButtonPatch.Focused(node)) next = i;
            }
            for (int i = 0; i < visible.Count; i++)
            {
                var node = visible[i].Node;
                Align(node, sheet, Discovery(i, visible.Count));
                if (ButtonPatch.Focused(node)) next = i + 24;
            }
            if (!finished || next != focus) sheet.QueueRedraw();
            focus = next;
            finished = Done();
        }

        // The native entrance tween writes its old position after ProcessFrame. Center the
        // button itself before drawing, including the first visible frame and re-entry.
        var alignMenu = Guarded(() =>
        {
            var current = menu.Position;
            var target = MenuPosition(ui.Size, menu.Size, current, menu.Visible, daily.Visible);
            if (!current.IsEqualApprox(target)) menu.Position = target;
        });
        var step = Guarded(Update);
        void BoardChanged()
        {
            if (leaderboard.Visible) undo.Dispose();
        }
        Update();
        Paint(sheet, Draw);
        leaderboard.VisibilityChanged += BoardChanged;
        undo.Remember(leaderboard, () => leaderboard.VisibilityChanged -= BoardChanged);
        screen.TreeExiting += undo.Dispose;
        undo.Remember(screen, () => screen.TreeExiting -= undo.Dispose);
        var tree = screen.GetTree();
        tree.ProcessFrame += step;
        undo.Remember(tree, () => tree.ProcessFrame -= step);
        RenderingServer.FramePreDraw += alignMenu;
        undo.Remember(() => RenderingServer.FramePreDraw -= alignMenu);
        GD.Print("[Endfield-UI] Run summary UI attached");
    }

    private void IgnoreDecorations(Control node)
    {
        if (node is NButton) return;
        var filter = node.MouseFilter;
        if (filter != Control.MouseFilterEnum.Ignore)
        {
            undo.Remember(node, () => node.MouseFilter = filter);
            node.MouseFilter = Control.MouseFilterEnum.Ignore;
        }
        foreach (var child in node.GetChildren().OfType<Control>()) IgnoreDecorations(child);
    }

    private static Texture2D Texture(Control owner, string path) =>
        owner.GetNode<TextureRect>(path).Texture ?? throw new InvalidOperationException("Missing summary icon");

    private static void Align(Control node, Control sheet, Rect2 box)
    {
        if (node.Size.X <= 0 || node.Size.Y <= 0 || node.Modulate.A < .99f) return;
        // Native buttons live outside the scaled sheet. Map both corners into their canvas.
        var bounds = sheet.GetGlobalTransform() * box;
        var scale = bounds.Size / node.Size;
        if (!node.Scale.IsEqualApprox(scale)) node.Scale = scale;
        if (!node.GlobalPosition.IsEqualApprox(bounds.Position)) node.GlobalPosition = bounds.Position;
    }

    private void SummaryButton(NButton button)
    {
        var label = button.GetNode<Label>("Label");
        var hint = button.GetNode<Control>("HotkeyIcon");
        undo.Fade(button.GetNode<TextureRect>("Image"));
        undo.Fade(label);
        FitButton(button, hint);
        Paint(button, () => ResultPaint.Continue(button, label.Text, zh, label.Text switch
        {
            "解锁" => "UNLOCK", "主菜单" => "MAIN MENU", "排行榜" => "LEADERBOARD", _ => "CONTINUE"
        }));
    }
}
