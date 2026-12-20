using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.UI;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using MegaCrit.Sts2.Core.Nodes.Screens.CustomRun;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using MegaCrit.Sts2.Core.Saves;

namespace SpireSelect.Modes;

internal abstract partial class CustomScreen : SubmenuView
{
    protected sealed record Effect(NRunModifierTickbox Button, Texture2D Icon, string Name, string Description, bool Bad);
    protected Effect[] effects = null!;
    protected readonly List<Effect> selected = [];
    protected NScrollableContainer scroll = null!;
    protected readonly NConfirmButton start;
    protected readonly LocTable? english = AccessTools.Field(typeof(LocTable), "_fallback")?
        .GetValue(LocManager.Instance.GetTable("characters")) as LocTable;
    protected CollectionPortrait portrait = null!;
    protected CustomLayout Page => new(layout);
    protected override int Count => effects.Length;
    private Control list = null!;
    private VBoxContainer content = null!;
    protected Control caption = null!, rows = null!;
    private Control mask = null!;
    private Control rowClip = null!;
    private float lastRowEnd;
    private readonly bool saved;
    private Effect[] drawOrder = null!;

    protected CustomScreen(NSubmenu screen, bool zh) : base(screen, zh)
    {
        saved = screen is NCustomRunLoadScreen or NMultiplayerLoadGameScreen;
        start = screen.GetNode<NConfirmButton>("ConfirmButton");
    }

    private NCustomRunModifiersList CreateSavedList(SerializableRun run)
    {
        const string path = "res://scenes/screens/custom_run/modifiers_list.tscn";
        var scene = ResourceLoader.Load<PackedScene>(path)
            ?? throw new InvalidOperationException("Missing custom modifiers scene");
        var panel = scene.Instantiate<NCustomRunModifiersList>();
        restore.Remember(panel, () =>
        {
            panel.Hide();
            panel.QueueFree();
        });
        panel.Name = "SpireSavedModifiers";
        panel.Modulate = Colors.Transparent;
        // The native scroll container needs to be in the tree before syncing.
        screen.AddChild(panel);
        panel.SetAnchorsPreset(Control.LayoutPreset.TopLeft);
        panel.Initialize(MultiplayerUiMode.Load);
        panel.SyncModifierList(run.Modifiers.Select(ModifierModel.FromSerializable).ToList());
        return panel;
    }

    protected void MountCommon(Action paintCaption, SerializableRun? supplementalList = null)
    {
        if (supplementalList != null) list = CreateSavedList(supplementalList);
        else
        {
            list = screen.GetNode<NCustomRunModifiersList>("%ModifiersList");
            var right = screen.GetNode<Control>("RightContainer");
            restore.Fade(right);
            IgnorePanels(right);
        }
        scroll = list.GetNode<NScrollableContainer>("ScrollContainer");
        mask = scroll.GetNode<Control>("Mask");
        content = mask.GetNode<VBoxContainer>("Content");
        var bad = ModelDb.BadModifiers.Select(m => m.GetType()).ToHashSet();
        effects = content.GetChildren().Where(n => !n.IsQueuedForDeletion()).Select(node =>
        {
            if (node is not NRunModifierTickbox { Modifier: { } model } button)
                throw new InvalidOperationException("Unknown modifier control");
            var text = button.GetNode<RichTextLabel>("%Description").GetParsedText();
            int colon = text.IndexOfAny(['：', ':']);
            var description = colon < 0 ? text : text[(colon + 1)..].Trim();
            if (description.Length == 0) throw new InvalidOperationException("Empty modifier description");
            return new Effect(button, model.Icon, model.Title.GetFormattedText(), description, bad.Contains(model.GetType()));
        }).ToArray();
        if (effects.Length == 0) throw new InvalidOperationException("Missing custom modifiers");
        // Keep native scroll geometry in scene order. Only reorder the read-only labels and icons.
        drawOrder = saved ? effects.OrderByDescending(effect => effect.Button.IsTicked).ToArray() : effects;
        if (saved) selected.AddRange(drawOrder.TakeWhile(effect => effect.Button.IsTicked));

        restore.Fade(start);
        foreach (var node in new Control[] { start, scroll.Scrollbar })
        {
            restore.Geometry(node);
            node.PivotOffset = Vector2.Zero;
        }
        portrait = new CollectionPortrait(canvas);
        restore.Remember(canvas, portrait.Dispose);
        caption = Layer(canvas, "CustomCaption", paintCaption);
        rowClip = new Control
        {
            Name = "CustomListViewport", MouseFilter = Control.MouseFilterEnum.Ignore, ClipContents = true
        };
        canvas.AddChild(rowClip);
        rows = Layer(rowClip, "CustomEffects", PaintRows);
        restore.Remember(scroll, () =>
        {
            scroll.UpdatePadding();
            scroll.InstantlyScrollToTop();
        });
        restore.Geometry(content);
        restore.Geometry(list);
        var clip = mask.ClipContents;
        var separation = content.GetThemeConstant("separation");
        restore.Remember(mask, () => mask.ClipContents = clip);
        restore.Remember(content, () =>
        {
            content.AddThemeConstantOverride("separation", separation);
            content.QueueSort();
        });
        mask.ClipContents = true;
        content.AddThemeConstantOverride("separation", 0);
        scroll.InstantlyScrollToTop();
        foreach (var effect in effects)
        {
            var button = effect.Button;
            var minimum = button.CustomMinimumSize;
            var original = button.GetNode<Control>("HBoxContainer");
            var visible = original.Visible;
            restore.Remember(button, () => button.CustomMinimumSize = minimum);
            restore.Remember(original, () => original.Visible = visible);
            // Prevent the old wrapping label from setting a second, larger minimum height.
            original.Hide();
        }
        BindRows();
    }

    private void BindRows()
    {
        // The VBox can finish sorting after ResizeCommon, once the old labels have shrunk.
        bool aligning = false;
        void MeasureRows()
        {
            try
            {
                var last = Array.FindLast(effects, e => e.Button.Visible && !e.Button.IsQueuedForDeletion());
                lastRowEnd = last?.Button.GetRect().End.Y ?? 0;
                scroll.UpdatePadding(0, CustomLayout.BottomPadding(content.Size.Y, lastRowEnd, mask.Size.Y));
                AlignRows();
            }
            catch (Exception error) { Fail(error); }
        }

        // Native scrolling runs after ProcessFrame. Move the click targets and skin together.
        void AlignRows()
        {
            if (aligning) return;
            aligning = true;
            try
            {
                var position = content.Position;
                float y = CustomLayout.ScrollY(position.Y, lastRowEnd, mask.Size.Y);
                if (position.Y != y) content.Position = new(position.X, y);
                rows.QueueRedraw();
            }
            catch (Exception error) { Fail(error); }
            finally { aligning = false; }
        }
        content.ItemRectChanged += AlignRows;
        content.SortChildren += MeasureRows;
        restore.Remember(content, () =>
        {
            content.ItemRectChanged -= AlignRows;
            content.SortChildren -= MeasureRows;
        });
    }

    protected Control Layer(Control parent, string name, Action draw)
    {
        var layer = new Control { Name = name, MouseFilter = Control.MouseFilterEnum.Ignore };
        parent.AddChild(layer);
        layer.Draw += () =>
        {
            try { draw(); }
            catch (Exception e) { Fail(e); }
        };
        return layer;
    }

    protected void IgnorePanels(Control node)
    {
        if (node is NClickableControl or LineEdit || node == list) return;
        var filter = node.MouseFilter;
        restore.Remember(node, () => node.MouseFilter = filter);
        node.MouseFilter = Control.MouseFilterEnum.Ignore;
        foreach (var child in node.GetChildren().OfType<Control>()) IgnorePanels(child);
    }

    protected void ResizeCommon(bool compact)
    {
        var page = Page;
        portrait.SetBounds(compact ? page.Portrait : page.Stage);
        caption.QueueRedraw();
        rowClip.Position = page.List.Position;
        rowClip.Size = rows.Size = page.List.Size;
        var scale = layout.Page.Scale;
        list.Size = page.List.Size * scale;
        list.GlobalPosition = canvas.GetGlobalTransform() * page.List.Position;
        for (int i = 0; i < effects.Length; i++)
        {
            float height = saved ? CustomLayout.SavedRowHeight(i, selected.Count) : CustomLayout.RowHeight;
            effects[i].Button.CustomMinimumSize = new(0, height * scale);
        }
        content.Size = new(content.Size.X, 0);
        content.QueueSort();
    }

    protected void Fit(Control node, Rect2 box)
    {
        var local = node.GetParent<Control>().GetGlobalTransform().AffineInverse() * canvas.GetGlobalTransform();
        var position = local * box.Position;
        var scale = local.Scale * box.Size / node.Size.Max(Vector2.One);
        if (!node.Scale.IsEqualApprox(scale)) node.Scale = scale;
        if (!node.Position.IsEqualApprox(position)) node.Position = position;
    }
}
