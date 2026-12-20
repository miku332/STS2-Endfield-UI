using Godot;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;

namespace SpireSelect.Rewards;

internal sealed class CardRewardView
{
    private readonly Restore undo = new();
    private bool zh;

    public static void Attach<T>(T node, Action<CardRewardView, T> mount) where T : Control
    {
        var view = new CardRewardView();
        try
        {
            var language = LocManager.Instance?.Language;
            if (language is not ("zhs" or "eng") || node.GetType() != typeof(T)) return;
            view.zh = language == "zhs";
            mount(view, node);
            node.TreeExiting += view.undo.Dispose;
            view.undo.Remember(node, () => node.TreeExiting -= view.undo.Dispose);
        }
        catch (Exception error) { view.Fail(error); }
    }

    public static void Title(CardRewardView view, NCardRewardSelectionScreen screen)
    {
        var banner = screen.GetNode<Control>("UI/Banner");
        var label = banner.GetNode<Label>("%Label");
        if (string.IsNullOrWhiteSpace(label.Text)) return;

        // Keep the banner tween and its viewport anchor, replacing only its pixels.
        var title = new Control { Name = "SpireCardRewardTitle", MouseFilter = Control.MouseFilterEnum.Ignore };
        banner.AddChild(title);
        view.undo.Remember(title, () => { title.Hide(); title.QueueFree(); });
        if (title.GetParent() != banner) throw new InvalidOperationException("Missing title layer");
        title.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var tint = banner.SelfModulate;
        view.undo.Remember(banner, () => banner.SelfModulate = tint);
        banner.SelfModulate = Colors.Transparent;
        view.undo.Fade(label);
        view.Paint(title, () => title.RoomHeader(title.Size / 2 + Vector2.Up * 36,
            label.Text, "CHOOSE A CARD", view.zh, view.zh ? 148 : 202));
        GD.Print("[Endfield-UI] Card reward UI attached");
    }

    public static void Button(CardRewardView view, NCardRewardAlternativeButton button)
    {
        if (button.GetParent() is not HBoxContainer row ||
            row.GetParent()?.GetParent() is not NCardRewardSelectionScreen) return;
        StyleChoice(view, button);
    }

    public static void Skip(CardRewardView view, NChoiceSelectionSkipButton button) => StyleChoice(view, button);

    private static void StyleChoice(CardRewardView view, NButton button)
    {
        var label = button.GetNode<Label>("Label");
        var image = button.GetNode<Control>("Image");
        var caption = label.Text switch
        {
            "跳过" or "Skip" => "SKIP",
            "献祭" or "Sacrifice" => "SACRIFICE",
            "重掷" or "Reroll" => "REROLL",
            _ => null
        };
        if (caption == null) return;
        var undo = view.undo;
        undo.Fade(label);
        undo.Fade(image);
        RewardState state = default;
        void Update()
        {
            try
            {
                bool hot = button.IsEnabled && ButtonPatch.Focused(button);
                var next = new RewardState(button.IsEnabled, hot, hot && ButtonPatch.Pressed(button), caption == "SKIP");
                if (next == state) return;
                state = next;
                button.QueueRedraw();
            }
            catch (Exception error) { view.Fail(error); }
        }
        view.Paint(button, () => RewardPaint.Proceed(button, label.Text, state, view.zh, caption));
        var tree = button.GetTree();
        tree.ProcessFrame += Update;
        undo.Remember(tree, () => tree.ProcessFrame -= Update);
    }

    private void Paint(Control node, Action paint)
    {
        void Draw()
        {
            try { paint(); }
            catch (Exception error) { Fail(error); }
        }
        node.Draw += Draw;
        undo.Remember(node, () => { node.Draw -= Draw; node.QueueRedraw(); });
        node.QueueRedraw();
    }

    private void Fail(Exception error)
    {
        undo.Dispose();
        GD.PushWarning($"[Endfield-UI] Original card reward control retained: {error.GetType().Name}");
    }
}
