using System.Text.RegularExpressions;
using Godot;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Nodes.RestSite;

namespace SpireSelect.RestSites;

internal sealed class RestChoice(NRestSiteButton button, Player me, bool zh)
{
    private static readonly Regex Tags = new(@"\[/?(?:gold|green|blue|red|orange|purple|b|i)\]");
    private Texture2D icon = null!;
    private string title = "", label = "", summary = "";
    private bool enabled, focused, pressed, extra;
    private RestTarget? target;
    private int maxHp;
    public bool Executing => RestPatch.IsMending(button);

    public void Attach(Restore undo)
    {
        var minimum = button.CustomMinimumSize;
        undo.Remember(button, () => button.CustomMinimumSize = minimum);
        undo.Fade(button.GetNode<Control>("Visuals"));
        undo.Fade(button.GetNode<Label>("Label"));
        icon = button.GetNode<TextureRect>("Visuals/Icon").Texture ?? button.Option.Icon;
        _ = RestLayout.Icon(icon.GetSize());
        title = button.Option.Title.GetFormattedText();
        label = zh ? RestPatch.Subtitle(button.Option) : "";
        enabled = button.Option.IsEnabled;
        maxHp = me.Creature.MaxHp;
        Describe();
    }

    private void Describe()
    {
        var original = button.Option.Description.GetFormattedText();
        var plain = Tags.Replace(original, "").Trim();
        summary = plain.Split('\n')[0].TrimEnd('。', '.');
        extra = plain.Contains('\n') || plain.Contains('[') || plain.Length > (zh ? 22 : 46);
        if (!enabled) return;
        if (button.Option is HealRestSiteOption)
        {
            int amount = (int)HealRestSiteOption.GetHealAmount(me);
            var percent = Regex.Match(summary, @"\d+%").Value;
            var suffix = percent != "" && amount == (int)HealRestSiteOption.GetBaseHealAmount(me.Creature)
                ? $" ({percent})" : "";
            summary = zh ? $"回复 {amount} 点生命值{suffix}" : $"Heal {amount} HP{suffix}";
        }
        else if (button.Option is MendRestSiteOption)
        {
            var percent = Regex.Match(summary, @"\d+%").Value;
            if (percent != "") summary = zh ? $"为队友回复 {percent} 生命值" : $"Heal an ally for {percent} HP";
        }
        else if (zh && button.Option is SmithRestSiteOption)
            summary = summary.Replace("你牌组", "牌组").Replace("1张", " 1 张");
    }

    public void Resize(RestLayout layout)
    {
        button.CustomMinimumSize = new(layout.Width, layout.Height);
        button.QueueRedraw();
    }

    public bool Update(RestTarget? hovered)
    {
        if (!GodotObject.IsInstanceValid(button) || button.IsQueuedForDeletion()) return false;
        bool mending = button.Option is MendRestSiteOption && Executing;
        bool focus = mending || (button.IsEnabled && ButtonPatch.Focused(button));
        bool down = focus && enabled && ButtonPatch.Pressed(button);
        var next = mending ? hovered : null;
        if (focused != focus || down != pressed || target != next || maxHp != me.Creature.MaxHp)
        {
            if (maxHp != me.Creature.MaxHp || (focus && !focused && !mending)) Describe();
            maxHp = me.Creature.MaxHp;
            focused = focus;
            pressed = down;
            target = next;
            button.QueueRedraw();
        }
        return focus && extra;
    }

    public void Draw() => RestPaint.Card(button, icon, title, label, summary, enabled, focused, pressed, target, zh);
}
