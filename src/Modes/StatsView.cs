using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Nodes.Screens.StatsScreen;
using MegaCrit.Sts2.Core.Saves;

namespace SpireSelect.Modes;

internal sealed partial class StatsView : SubmenuView
{
    private sealed record Role(CharacterModel Model, string Title, string English, Texture2D? Icon,
        string Ascension, string Wins, string Losses, float Fraction,
        string Streak, string Best, string Playtime, string Fastest);
    private sealed record Summary(Texture2D? Icon, string Top, string Bottom, IHoverTip? Tip);

    private readonly Role[] roles;
    private readonly Summary[] summary;
    private readonly Control grid, tabs;
    private CollectionPortrait portrait = null!;
    private Control strip = null!;
    private NButton toggle = null!, previous = null!, next = null!, statsTab = null!;
    private NButton[] choices = [], cells = [];
    private NButton? hot, tipOwner;
    private int start, selected;
    private bool overall, moveFocus, arrange = true;
    private StatsLayout Page => new(layout);
    protected override int Count => roles.Length;
    protected override Rect2 BackBox => new CollectionLayout(layout).Back;

    public StatsView(NStatsScreen screen, bool zh) : base(screen, zh)
    {
        grid = screen.GetNode<NGeneralStatsGrid>("%StatsGrid");
        tabs = screen.GetNode<Control>("%Tabs");
        // Do not cover a new native feature or a replacement tab supplied by another mod.
        if (screen.GetNode<NButton>("%Achievements").IsEnabled ||
            grid.GetNode<NButton>("ShareButton").IsEnabled)
            throw new InvalidOperationException("Additional stats controls enabled");

        var field = AccessTools.Field(typeof(NCharacterStats), "_characterStats");
        var english = zh ? AccessTools.Field(typeof(LocTable), "_fallback")?
            .GetValue(LocManager.Instance.GetTable("characters")) as LocTable : null;
        Role ReadRole(NCharacterStats row)
        {
            if (field?.GetValue(row) is not CharacterStats { Id: { } id } stats)
                throw new InvalidOperationException("Missing character statistics");
            var model = ModelDb.GetById<CharacterModel>(id);
            var icon = row.GetNode<Control>("%CharacterIcon").GetChildren().OfType<TextureRect>()
                .FirstOrDefault(child => child.Texture != null)?.Texture;
            if (icon == null)
            {
                try { icon = model.IconTexture; }
                catch (Exception ex) { GD.PushWarning($"[Endfield-UI] Stats icon: {ex.GetType().Name}"); }
            }
            var title = row.GetNode<Label>("%NameLabel").Text;
            string key = model.Title.LocEntryKey;
            string caption = english?.HasEntry(key) == true ? english.GetRawText(key).ToUpperInvariant() : "";
            var mode = stats.StandardStats;
            return new(model, title, caption, icon,
                stats.MaxAscension.ToString(), mode.TotalWins.ToString(), mode.TotalLosses.ToString(),
                StatsLayout.WinFraction(mode.TotalWins, mode.TotalLosses),
                mode.CurrentWinStreak.ToString(), mode.BestWinStreak.ToString(), TimeFormatting.Format(stats.Playtime),
                mode.FastestWinTime < 0 ? "—" : TimeFormatting.Format(mode.FastestWinTime));
        }

        // LoadStats queues old rows for deletion before appending the new profile's data.
        roles = screen.GetNode<Control>("%CharacterStatsContainer").GetChildren()
            .Where(n => !n.IsQueuedForDeletion()).Cast<NCharacterStats>().Select(ReadRole).ToArray();
        var tip = AccessTools.Field(typeof(NStatEntry), "_hoverTip");
        summary = screen.GetNode<Control>("%GridContainer").GetChildren().Where(n => !n.IsQueuedForDeletion())
            .Cast<NStatEntry>().Select(entry =>
            {
                string Read(string path)
                {
                    var label = entry.GetNode<RichTextLabel>(path);
                    return label.Visible ? label.GetParsedText() : "";
                }
                return new Summary(entry.GetNode<TextureRect>("%Icon").Texture, Read("%TopLabel"),
                    Read("%BottomLabel"), tip?.GetValue(entry) as IHoverTip);
            }).ToArray();
        if (summary.Length != 9) throw new InvalidOperationException("Unknown overall stats grid");
        overall = roles.Length == 0;
    }

    protected override void Mount()
    {
        foreach (var node in new[] { grid, tabs })
        {
            bool visible = node.Visible;
            restore.Remember(node, () => node.Visible = visible);
            node.Hide();
        }
        portrait = new CollectionPortrait(canvas);
        restore.Remember(canvas, () => { ClearTip(); portrait.Dispose(); });
        strip = new Control { Name = "StatsRoster", ClipContents = true, MouseFilter = Control.MouseFilterEnum.Stop };
        canvas.AddChild(strip);
        strip.GuiInput += OnWheel;
        toggle = Button(canvas, () => ShowOverall(!overall));
        toggle.FocusNeighborLeft = toggle.FocusNeighborRight = toggle.FocusNeighborBottom = toggle.GetPath();
        statsTab = Button(canvas, () => ShowOverall(false), false);
        previous = Button(canvas, () => Scroll(-1), false);
        next = Button(canvas, () => Scroll(1), false);
        previous.GuiInput += OnWheel;
        next.GuiInput += OnWheel;
        choices = roles.Select((_, i) =>
        {
            var button = Button(strip, () => Choose(i));
            button.GuiInput += OnWheel;
            button.FocusEntered += () => { if (directional) Choose(i); };
            return button;
        }).ToArray();
        cells = summary.Select((_, i) => Button(canvas, null)).ToArray();
        for (int i = 0; i < choices.Length; i++)
        {
            var b = choices[i];
            b.FocusNeighborLeft = choices[Math.Max(0, i - 1)].GetPath();
            b.FocusNeighborRight = choices[Math.Min(i + 1, choices.Length - 1)].GetPath();
            b.FocusNeighborTop = b.GetPath();
            b.FocusNeighborBottom = toggle.GetPath();
        }
        for (int i = 0; i < cells.Length; i++)
        {
            var b = cells[i];
            b.FocusNeighborLeft = cells[i % 3 == 0 ? i : i - 1].GetPath();
            b.FocusNeighborRight = cells[i % 3 == 2 ? i : i + 1].GetPath();
            b.FocusNeighborTop = cells[i < 3 ? i : i - 3].GetPath();
            b.FocusNeighborBottom = (i < 6 ? cells[i + 3] : Count > 0 ? toggle : b).GetPath();
        }
    }

    private NButton Button(Control parent, Action? click, bool navigable = true)
    {
        var b = new NButton { FocusMode = navigable ? Control.FocusModeEnum.All : Control.FocusModeEnum.None,
            MouseFilter = Control.MouseFilterEnum.Stop, MouseDefaultCursorShape = click == null
                ? Control.CursorShape.Arrow : Control.CursorShape.PointingHand };
        parent.AddChild(b);
        if (click != null) b.Released += _ => click();
        return b;
    }

    private void ShowOverall(bool value)
    {
        if (Count == 0) return;
        if (overall != value) moveFocus = directional;
        overall = value;
        start = Page.Reveal(start, selected);
        arrange = true;
    }

    private void Choose(int index)
    {
        selected = index;
        ShowOverall(false);
    }

    private void OnWheel(InputEvent input)
    {
        if (input is not InputEventMouseButton { Pressed: true } wheel || overall) return;
        int step = wheel.ButtonIndex switch
        {
            MouseButton.WheelDown or MouseButton.WheelRight => 1,
            MouseButton.WheelUp or MouseButton.WheelLeft => -1,
            _ => 0
        };
        if (step == 0 || Page.Last == 0) return;
        Scroll(step);
        strip.AcceptEvent();
    }

    private void Scroll(int step)
    {
        start = Page.Scroll(start, step);
        arrange = true;
    }

    private void Arrange()
    {
        arrange = false;
        static void Set(Control node, Rect2 r)
        {
            node.Position = r.Position;
            node.Size = r.Size;
        }
        var p = Page;
        portrait.SetBounds(p.Stage);
        Set(strip, p.Strip);
        Set(statsTab, p.Tab(0));
        Set(toggle, p.Toggle);
        Set(previous, p.Arrow(false));
        Set(next, p.Arrow(true));
        portrait.Visible = strip.Visible = !overall;
        toggle.Visible = Count != 0;
        previous.Visible = next.Visible = !overall && p.Last > 0;
        previous.SetEnabled(start > 0);
        next.SetEnabled(start < p.Last);
        for (int i = 0; i < choices.Length; i++)
        {
            var box = p.Slot(i - start);
            box.Position -= p.Strip.Position;
            Set(choices[i], box);
            // Keep offscreen neighbors reachable with a controller, never clickable under arrows.
            choices[i].MouseFilter = i < start || i >= start + p.Visible
                ? Control.MouseFilterEnum.Ignore : Control.MouseFilterEnum.Stop;
        }
        for (int i = 0; i < cells.Length; i++)
        {
            cells[i].Visible = overall;
            Set(cells[i], p.Summary(i));
        }
        toggle.FocusNeighborTop = (overall ? cells[^1] : choices[selected]).GetPath();
        canvas.QueueRedraw();
    }

    private void ClearTip()
    {
        if (tipOwner != null && GodotObject.IsInstanceValid(tipOwner)) NHoverTipSet.Remove(tipOwner);
        tipOwner = null;
    }

    protected override void Refresh(Vector2 mouse, bool resized, ref HashCode hash)
    {
        if (resized || arrange) Arrange();
        var viewport = screen.GetViewport();
        if (directional && (moveFocus || viewport.GuiGetFocusOwner() == null) &&
            ActiveScreenContext.Instance.GetCurrentScreen() == screen)
        {
            (overall ? cells[0] : choices[selected]).GrabFocus();
        }
        moveFocus = false;
        hot = (directional ? viewport.GuiGetFocusOwner() : viewport.GuiGetHoveredControl()) as NButton;
        int cell = overall && hot != null ? Array.IndexOf(cells, hot) : -1;
        if (tipOwner != hot)
        {
            ClearTip();
            if (cell >= 0 && summary[cell].Tip is { } tip)
            {
                tipOwner = cells[cell];
                NHoverTipSet.CreateAndShow(tipOwner, tip, cell % 3 == 0 ? HoverTipAlignment.Right : HoverTipAlignment.Left);
            }
        }
        if (!overall) portrait.Show(roles[selected].Model);
        hash.Add(hot);
        hash.Add(selected);
        hash.Add(start);
        hash.Add(overall);
        hash.Add(directional);
    }

    protected override void AlignContent()
    {
        var size = Page.Stage.Size;
        float scale = Math.Min(size.X / 920, size.Y / 849);
        portrait.Align(new(size.X / 2, size.Y - 849 * scale), .86f * scale);
    }
}
