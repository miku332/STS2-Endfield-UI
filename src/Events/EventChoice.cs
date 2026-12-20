using Godot;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Nodes.Events;
using static SpireSelect.Events.EventLayout;
using static SpireSelect.Events.EventView;
using static SpireSelect.UiTheme;

namespace SpireSelect.Events;

internal sealed class EventChoice(NEventOptionButton button)
{
    private MegaRichTextLabel label = null!;
    private NinePatchRect warning = null!, confirmation = null!;
    private string title = "", body = "", highlighted = "";
    private float divider, red, blue;
    private bool locked, focused;

    public void Attach(Restore page, int index)
    {
        label = Need<MegaRichTextLabel>(button, "Text");
        warning = Need<NinePatchRect>(button, "RedFlash");
        confirmation = Need<NinePatchRect>(button, "BlueFlash");
        foreach (string name in new[] { "Shadow", "Outline", "Image" })
            Set(page, Need<NinePatchRect>(button, name), "self_modulate", Colors.Transparent);

        locked = button.Option.IsLocked;
        string original = label.Text;
        (title, body) = EventText.Split(original);
        if (title.Length > 0 && body.Length > 0)
        {
            divider = Divider(Shared.Bold.GetStringSize(title, fontSize: 32).X,
                Shared.Bold.GetStringSize(title, fontSize: 22).X);
            if (divider == 0) (title, body) = ("", original);
        }
        highlighted = EventText.OnLight(body);

        // AnimateIn captures the button's position in a deferred call. Establish the
        // same starting row as the VBox now, then leave the native tween in control.
        float height = Row + (button.Event.Owner?.RunState.Players.Count > 1 ? 28 : 0);
        page.Geometry(button);
        Set(page, button, "custom_minimum_size", new Vector2(Width, height));
        button.Size = new(Width, height);
        button.PivotOffset = button.Size / 2;
        button.Position = new(0, index * (height + Gap));
        float left = divider > 0 ? divider + 25 : 69;
        page.Remember(label, () => { if (label.IsInsideTree()) label.Text = original; });
        page.Geometry(label);
        StyleText(page, label, Paper);
        label.Position = new(left, 9);
        label.Size = new(Width - left - 25, Row - 18);
        label.Text = body;
        Update();
    }

    public void Update()
    {
        // The game may free a page before it opens a card picker or a reward.
        if (!GodotObject.IsInstanceValid(button) || !button.IsInsideTree() || button.IsQueuedForDeletion()) return;
        bool focus = !locked && button.IsEnabled && ButtonPatch.Focused(button);
        float danger = warning.Modulate.A, flash = confirmation.Modulate.A;
        if (focus == focused && danger == red && flash == blue) return;
        red = danger;
        blue = flash;
        if (focus != focused)
        {
            focused = focus;
            label.AddThemeColorOverride("default_color", focused ? Ink : Paper);
            label.Text = focused ? highlighted : body;
        }
        button.QueueRedraw();
    }

    public void Draw()
    {
        const float y = Row / 2;
        var foreground = focused ? Ink : Paper;
        button.Cut(new(Vector2.Zero, button.Size), focused ? Yellow : locked ? KeyFill : Bar, 10);
        if (focused) button.DrawColoredPolygon([new(32, y - 10), new(45, y), new(32, y + 10)], Ink);
        if (red > 0) button.DrawRect(new(0, 0, 9, button.Size.Y), new Color(0.97f, .16f, .14f, .5f + red * .5f));
        if (blue > 0) button.DrawRect(new(0, 0, button.Size.X, 6), new Color(.16f, .65f, 1, blue));
        if (title.Length == 0) return;
        if (divider > 0) button.DrawLine(new(divider, y - 15), new(divider, y + 15), new Color(foreground, .44f));
        button.Text(title, 69, y, (divider > 0 ? divider : Width) - 94, 32, Shared.Bold,
            locked ? new Color("ff9993") : foreground);
    }
}
