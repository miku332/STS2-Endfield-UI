using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Screens.InspectScreens;
using SpireSelect.Cards;
using static SpireSelect.UiTheme;

namespace SpireSelect.Rewards;

// Open and both page buttons finish updating the native labels here, even while the screen is hidden.
[HarmonyPatch(typeof(NInspectRelicScreen), "UpdateRelicDisplay")]
internal static class RelicDetailPatch
{
    private static readonly ConditionalWeakTable<NInspectRelicScreen, RelicDetailView> Views = new();
    private static readonly System.Reflection.FieldInfo? Index = AccessTools.Field(typeof(NInspectRelicScreen), "_index");
    private static readonly System.Reflection.FieldInfo? Items = AccessTools.Field(typeof(NInspectRelicScreen), "_relics");
    private static readonly System.Reflection.FieldInfo? Tips = AccessTools.Field(typeof(NHoverTipSet), "_activeHoverTips");
    private static readonly System.Reflection.FieldInfo? English = AccessTools.Field(typeof(LocTable), "_fallback");

    internal static void Forget(NInspectRelicScreen screen) => Views.Remove(screen);

    [HarmonyPostfix]
    private static void Display(NInspectRelicScreen __instance)
    {
        var screen = __instance;
        Views.TryGetValue(screen, out var view);
        try
        {
            var local = LocManager.Instance;
            var language = local?.Language;
            if (language is not ("zhs" or "eng") || screen.GetType() != typeof(NInspectRelicScreen) ||
                Items?.GetValue(screen) is not IReadOnlyList<RelicModel> items || Index?.GetValue(screen) is not int index ||
                index < 0 || index >= items.Count || Tips?.GetValue(null) is not IDictionary<Control, NHoverTipSet> tips)
            {
                view?.Dispose();
                return;
            }
            if (view == null)
            {
                view = new RelicDetailView(screen, language == "zhs");
                Views.Add(screen, view);
                view.Mount();
            }
            tips.TryGetValue(screen, out var tip);
            // The original screen clears rarity for both locked and undiscovered items.
            string caption = "";
            if (language == "zhs" && view.Revealed && English?.GetValue(local?.GetTable("relics")) is LocTable table)
            {
                var key = items[index].Title.LocEntryKey;
                if (table.HasEntry(key)) caption = table.GetRawText(key).ToUpperInvariant();
            }
            view.Display(index, items.Count, caption, tip);
        }
        catch (Exception error)
        {
            view?.Dispose();
            GD.PushWarning($"[Endfield-UI] Original relic inspection retained: {error.GetType().Name}");
        }
    }
}

internal sealed class RelicDetailView(NInspectRelicScreen screen, bool zh) : IDisposable
{
    private readonly Control popup = screen.GetNode<Control>("Popup");
    private readonly NButton backstop = screen.GetNode<NButton>("Backstop");
    private readonly NButton left = screen.GetNode<NButton>("LeftArrow");
    private readonly NButton right = screen.GetNode<NButton>("RightArrow");
    private readonly Label name = screen.GetNode<Label>("%RelicName");
    private readonly Label rarity = screen.GetNode<Label>("%Rarity");
    private readonly TextureRect icon = screen.GetNode<TextureRect>("%RelicImage");
    private readonly RichTextLabel description = screen.GetNode<RichTextLabel>("%RelicDescription");
    private readonly RichTextLabel flavor = screen.GetNode<RichTextLabel>("%FlavorText");
    private readonly Restore undo = new();
    private readonly Control canvas = new() { Name = "SpireRelicDetail", Size = RelicDetailLayout.Size, MouseFilter = Control.MouseFilterEnum.Stop };
    private readonly RichTextLabel effect = new()
    {
        BbcodeEnabled = true, ScrollActive = false, MouseFilter = Control.MouseFilterEnum.Ignore,
        AutowrapMode = TextServer.AutowrapMode.WordSmart, Position = new(402, 202)
    };
    private NHoverTipSet? tips;
    private Control? tipText, tipCards;
    private Vector2 lastSize;
    private int index, total;
    private string subtitle = "", note = "";
    private bool disposed, directional, below;
    public bool Revealed => !string.IsNullOrWhiteSpace(rarity.Text);

    public void Mount()
    {
        screen.AddChild(canvas);
        undo.Remember(canvas, () => { canvas.Hide(); canvas.QueueFree(); });
        canvas.AddChild(effect);
        effect.AddThemeFontOverride("normal_font", Shared.Body);
        effect.AddThemeFontOverride("bold_font", Shared.Bold);
        effect.AddThemeColorOverride("default_color", Ink);
        effect.AddThemeConstantOverride("line_separation", 4);
        canvas.Draw += Draw;
        var visible = popup.Visible;
        undo.Remember(popup, () => popup.Visible = visible);
        popup.Hide();
        Backdrop.Frost(backstop, .32f, undo);
        Prepare(left, false);
        Prepare(right, true);
        screen.VisibilityChanged += Visibility;
        screen.TreeExiting += Dispose;
        RenderingServer.FramePreDraw += Align;
    }

    private void Prepare(NButton button, bool next)
    {
        undo.Geometry(button);
        undo.Fade(button.GetNode<Control>("TextureRect"));
        button.PivotOffset = Vector2.Zero;
        button.Size = RelicDetailLayout.Button;
        if (button.Size != RelicDetailLayout.Button) throw new InvalidOperationException("Unexpected arrow size");
        void Paint()
        {
            try { RelicDetailPaint.Arrow(button, next, ButtonPatch.Focused(button)); }
            catch (Exception error) { Fail(error); }
        }
        void Refresh() => button.QueueRedraw();
        button.Draw += Paint;
        button.MouseEntered += Refresh;
        button.MouseExited += Refresh;
        undo.Remember(button, () =>
        {
            button.Draw -= Paint;
            button.MouseEntered -= Refresh;
            button.MouseExited -= Refresh;
            button.QueueRedraw();
        });
        button.QueueRedraw();
    }

    public void Display(int current, int count, string caption, NHoverTipSet? tip)
    {
        if (icon.Texture == null || name.Text.Length == 0 || description.Text.Length == 0)
            throw new InvalidOperationException("Missing relic content");
        bool opening = total == 0;
        index = current;
        total = count;
        subtitle = caption;
        note = Revealed ? flavor.GetParsedText().Trim() : "";
        effect.Text = CardText.OnPaper(description.Text);
        effect.Size = new(480, note.Length == 0 ? 166 : 100);
        for (int size = 27; size >= 16; size--)
        {
            effect.AddThemeFontSizeOverride("normal_font_size", size);
            effect.AddThemeFontSizeOverride("bold_font_size", size + 1);
            if (effect.GetContentHeight() <= effect.Size.Y) break;
        }
        if (effect.GetContentHeight() > effect.Size.Y) throw new InvalidOperationException("Relic text exceeds panel");
        tips = tip;
        tipText = tip?.GetNodeOrNull<Control>("textHoverTipContainer");
        tipCards = tip?.GetNodeOrNull<Control>("cardHoverTipContainer");
        lastSize = Vector2.Zero;
        Align();
        if (disposed) return;
        canvas.QueueRedraw();
        if (opening) GD.Print("[Endfield-UI] Relic inspection UI attached");
    }

    private void Align()
    {
        if (disposed) return;
        try
        {
            var size = screen.Size;
            if (size.X <= 0 || size.Y <= 0) return;
            bool active = GodotObject.IsInstanceValid(tips) && tips!.IsInsideTree() && !tips.IsQueuedForDeletion();
            float height = active && GodotObject.IsInstanceValid(tipText) ? tipText!.Size.Y : 0;
            bool cards = active && GodotObject.IsInstanceValid(tipCards) && tipCards!.GetChildCount() > 0;
            var layout = new RelicDetailLayout(size, height, cards);
            if (lastSize != size)
            {
                lastSize = size;
                canvas.Position = layout.Panel.Position;
                canvas.Scale = Vector2.One * layout.Scale;
                if (active) tips!.SetAlignment(screen.GetGlobalTransform() * layout.TipAnchor, HoverTipAlignment.Right);
            }
            // Native Open animates both X coordinates after UpdateRelicDisplay. Keep the hit areas on the artwork.
            void Fit(NButton button, bool next)
            {
                var pos = layout.Arrow(next).Position;
                if (!button.Position.IsEqualApprox(pos)) button.Position = pos;
                if (!button.Scale.IsEqualApprox(canvas.Scale)) button.Scale = canvas.Scale;
            }
            Fit(left, false);
            Fit(right, true);
            if (canvas.Modulate != popup.Modulate) canvas.Modulate = popup.Modulate;
            bool controller = NControllerManager.Instance?.IsUsingDirectionalNavigation == true;
            if (below == layout.Below && directional == controller) return;
            below = layout.Below;
            directional = controller;
            canvas.QueueRedraw();
        }
        catch (Exception error) { Fail(error); }
    }

    private void Draw()
    {
        if (disposed) return;
        try
        {
            RelicDetailPaint.Panel(canvas, zh, index, total, directional, below);
            RelicDetailPaint.Content(canvas, icon.Texture, icon.SelfModulate, name.Text, subtitle,
                rarity.Text, rarity.Modulate, note);
        }
        catch (Exception error) { Fail(error); }
    }

    private void Visibility() { if (!screen.Visible) Dispose(); }
    private void Fail(Exception error)
    {
        Dispose();
        GD.PushWarning($"[Endfield-UI] Original relic inspection restored: {error.GetType().Name}");
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        RelicDetailPatch.Forget(screen);
        RenderingServer.FramePreDraw -= Align;
        screen.VisibilityChanged -= Visibility;
        screen.TreeExiting -= Dispose;
        canvas.Draw -= Draw;
        undo.Dispose();
    }
}
