using Godot;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens.ProfileScreen;

namespace SpireSelect.Modes;

internal sealed partial class ProfileView : SubmenuView
{
    private sealed class Slot(NProfileButton card, NDeleteProfileButton delete)
    {
        public readonly NProfileButton Card = card;
        public readonly NDeleteProfileButton Delete = delete;
        public readonly Label DeleteTitle = delete.GetNode<Label>("MegaLabel");
        public readonly RichTextLabel Title = card.GetNode<RichTextLabel>("Background/Title");
        public readonly RichTextLabel Description = card.GetNode<RichTextLabel>("Background/Info");
        public readonly TextureRect Icon = card.GetNode<TextureRect>("Background/ProfileIcon/Icon");
        public readonly Control Current = card.GetNode<Control>("Background/CurrentProfileIndicator");
        public ButtonState Highlight, Danger;
        public Rect2 Box, DeleteBox;
        public string Source = "", Text = "";
        public ProfileInfo? Info;
    }

    private readonly HBoxContainer row;
    private readonly Control message, overlay;
    private readonly Slot[] slots;
    private readonly string dateFormat = new LocString("main_menu_ui", "PROFILE_SCREEN.BUTTON.dateFormat").GetFormattedText();
    private int selected;
    private bool initial = true;
    protected override float TowerOpacity => .32f;
    protected override int Count => slots.Length;

    public ProfileView(NProfileScreen screen, bool zh) : base(screen, zh)
    {
        row = screen.GetNode<HBoxContainer>("HBoxContainer");
        message = screen.GetNode<Control>("ChooseProfileMessage");
        overlay = screen.GetNode<Control>("LoadingOverlay");
        slots = Enumerable.Range(1, 3).Select(i => new Slot(row.GetNode<NProfileButton>($"ProfileButton{i}"),
            screen.GetNode<NDeleteProfileButton>($"DeleteProfileButton{i}"))).ToArray();
        if (row.ClipContents || !row.Scale.IsEqualApprox(Vector2.One))
            throw new InvalidOperationException("Unexpected profile container");
    }

    protected override void Mount()
    {
        restore.Fade(message);
        restore.Fade(row);
        row.SortChildren += Align;
        restore.Remember(row, () =>
        {
            row.SortChildren -= Align;
            if (row.IsInsideTree()) row.QueueSort();
        });
        foreach (var slot in slots)
        {
            restore.Fade(slot.Delete);
            foreach (Control button in new Control[] { slot.Card, slot.Delete })
            {
                restore.Geometry(button);
                var minimum = button.CustomMinimumSize;
                var clip = button.ClipContents;
                restore.Remember(button, () =>
                {
                    button.CustomMinimumSize = minimum;
                    button.ClipContents = clip;
                });
                // The native delete label extends below the button. Keep its input inside the painted area.
                button.CustomMinimumSize = Vector2.Zero;
                button.ClipContents = true;
            }
        }
    }

    protected override void Refresh(Vector2 mouse, bool resized, ref HashCode hash)
    {
        if (row.GetChildCount() != Count || !row.Visible) throw new InvalidOperationException("Custom profile slots");
        var page = new ProfileLayout(layout);
        bool blocked = overlay.Visible || NModalContainer.Instance?.OpenModal != null;
        int hot = -1, current = -1, remove = -1;
        for (int i = 0; i < Count; i++)
        {
            var slot = slots[i];
            if (!slot.Card.Visible || slot.Icon.Texture == null) throw new InvalidOperationException("Missing profile card");
            if (slot.Current.Visible) current = i;
            bool saved = slot.Delete.Visible;
            var source = slot.Description.Text;
            if (resized || source != slot.Source || saved != slot.Info.HasValue)
            {
                slot.Source = source;
                slot.Text = slot.Description.GetParsedText().Trim();
                if (slot.Text.Length == 0) throw new InvalidOperationException("Missing profile description");
                slot.Info = ProfileInfo.Read(saved, slot.Text, dateFormat, LocManager.Instance.CultureInfo);
            }
            slot.DeleteBox = page.Delete(i);
            if (!blocked)
            {
                var area = page.Card(i, slot.Highlight.Sweep);
                if (ModeLayout.Highlighted(area, mouse, directional, slot.Card.HasFocus(), slot.Card.IsEnabled)) hot = i;
                if (saved && ModeLayout.Highlighted(slot.DeleteBox, mouse, directional, slot.Delete.HasFocus(), slot.Delete.IsEnabled)) remove = i;
            }
            hash.Add(slot.Current.Visible);
            hash.Add(slot.Title.Text);
            hash.Add(slot.Card.IsEnabled);
            hash.Add(slot.Delete.IsEnabled);
            hash.Add(slot.Icon.Texture);
            hash.Add(slot.Source);
            hash.Add(saved);
            hash.Add(slot.DeleteTitle.Text);
        }
        if (current < 0) throw new InvalidOperationException("Missing current profile");
        if (initial) selected = current;
        if (hot >= 0 || remove >= 0) selected = hot >= 0 ? hot : remove;
        float seconds = (float)screen.GetProcessDeltaTime();
        bool motion = !initial && ButtonPatch.Motion;
        for (int i = 0; i < Count; i++)
        {
            var slot = slots[i];
            slot.Highlight = slot.Highlight.Step(slot.Card.IsEnabled, hot == i,
                hot == i && ButtonPatch.Pressed(slot.Card), seconds, motion);
            slot.Danger = slot.Danger.Step(slot.Delete.Visible && slot.Delete.IsEnabled, remove == i,
                remove == i && ButtonPatch.Pressed(slot.Delete), seconds, motion);
            slot.Box = page.Card(i, slot.Highlight.Sweep);
            hash.Add(slot.Highlight);
            hash.Add(slot.Danger);
        }
        hash.Add(selected);
        initial = false;
    }

    protected override void AlignContent()
    {
        foreach (var slot in slots)
        {
            Place(slot.Card, slot.Box, row.Position);
            if (slot.Delete.Visible) Place(slot.Delete, slot.DeleteBox, Vector2.Zero);
        }
    }
}
