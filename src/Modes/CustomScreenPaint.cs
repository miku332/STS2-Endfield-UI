using Godot;
using MegaCrit.Sts2.Core.Models;
using static SpireSelect.UiTheme;

namespace SpireSelect.Modes;

internal abstract partial class CustomScreen
{
    protected virtual bool ReadOnlyRules => true;
    protected virtual Control? HoveredEffect => null;
    protected virtual void PaintRandom(Rect2 box) { }
    protected const HorizontalAlignment Center = HorizontalAlignment.Center;
    protected static readonly Color Good = new("145038"), Bad = new("85271e");

    protected void PaintStage(bool compact, CharacterModel? character)
    {
        canvas.DrawRect(layout.Background, Sheet);
        var stage = !compact ? Page.Stage : Page.Portrait;
        canvas.DrawRect(stage, Recess);
        var source = theme.Tower.GetSize();
        canvas.DrawTextureRectRegion(theme.Tower, stage, new(source * .19f, stage.Size * (source.X / 1280)),
            new Color(Ink, .27f));
        canvas.DrawSetTransform(stage.Position);
        if (compact)
        {
            canvas.DrawDashedLine(new(0, 76), new(336, 76), Rule, 1, 5);
            if (portrait.Empty && character?.IconTexture is { } fallback)
                canvas.DrawTextureRect(fallback, new(58, 40, 220, 220), false);
            canvas.DrawSetTransform(Vector2.Zero);
            return;
        }
        foreach (int y in new[] { 76, 285 })
            canvas.DrawDashedLine(new(0, y), new(760, y), Rule, 1, 5);
        canvas.DrawDashedLine(new(329, 0), new(329, 365), Rule, 1, 5);
        canvas.DrawPolyline([new(24,46),new(24,24),new(46,24)], Muted, 1.5f);
        canvas.DrawPolyline([new(24,319),new(24,341),new(46,341)], Muted, 1.5f);
        canvas.DrawPolyline([new(714,24),new(736,24),new(736,46)], Muted, 1.5f);
        canvas.DrawArc(new(566,201), 213, 2.3f, 4.36f, 100, Rule, 1, true);
        if (portrait.Empty && character?.IconTexture is { } icon)
            canvas.DrawTextureRect(icon, new(444, 75, 220, 220), false);
        canvas.DrawSetTransform(Vector2.Zero);
    }

    protected void PaintPartyCaption(string name, string key)
    {
        var p = Page.Stage.Position;
        float w = Math.Clamp(theme.Bold.GetStringSize(name, fontSize: 34).X + 52, 190, 336);
        caption.DrawSetTransform(p + new Vector2(0, 281));
        caption.DrawColoredPolygon([new(0,0), new(w-16,0), new(w,16), new(w,84), new(0,84)], Ink);
        bool bilingual = zh && english?.HasEntry(key) == true;
        if (bilingual) caption.Text(english!.GetRawText(key).ToUpperInvariant(), 20, 22, w - 40, 12, theme.Label, Paper);
        caption.Text(name, 20, bilingual ? 52 : 42, w - 40, 34, theme.Bold, Paper);
        caption.DrawSetTransform(Vector2.Zero);
    }

    protected void PaintHeader(bool locked, Control? modifierHint)
    {
        if (locked)
        {
            canvas.DrawArc(new(651, 66), 6, Mathf.Pi, Mathf.Tau, 16, Muted, 2, true);
            canvas.DrawRect(new(642, 66, 18, 12), Muted, false, 2);
            canvas.DrawLine(new(651, 70), new(651, 74), Muted, 2);
            canvas.Text(saved ? zh ? "沿用存档规则" : "Saved rules" : zh ? "由房主设置规则" : "Rules set by host", 671, 69, 171, 19, theme.Bold, Muted);
        }
        canvas.DrawRect(new(82, 124, 760, 4), Ink);
        canvas.DrawRect(new(910, 124, 928, 4), Ink);
        if (zh) canvas.Text("// MODIFIERS", 910, 51, 270, 14, theme.Label);
        canvas.Text(zh ? "特效" : "Modifiers", 910, zh ? 82 : 68, 250, 34, theme.Bold);
        canvas.KeyHint(modifierHint, 1116, 48);
        int count = selected.Count, shown = CustomLayout.SummaryIcons(count);
        float x = 1838 - shown * 58 - (shown < count ? 54 : 0);
        if (count != 0) canvas.DrawLine(new(x - 23, 42), new(x - 23, 92), Rule);
        canvas.Text(saved ? zh ? "已启用" : "Active" : zh ? "已选" : "Selected", x - 206, 67, 96, 20, theme.Body, Muted, HorizontalAlignment.Right);
        canvas.Text(count.ToString("00"), x - 100, 67, 60, 32, theme.Number, Ink, Center);
        for (int i = 0; i < shown; i++)
            canvas.DrawTextureRect(selected[i].Icon, new(x + 58 * i + 8, 42, 50, 50), false);
        if (count > shown) canvas.Text("+" + (count - shown), 1788, 67, 50, 22, theme.Number, Ink, Center);
        canvas.DrawSetTransform(Vector2.Zero);
    }

    private void PaintRows()
    {
        var page = Page;
        float scale = layout.Page.Scale;
        for (int i = 0; i < effects.Length; i++)
        {
            var effect = drawOrder[i];
            var button = effect.Button;
            var box = effects[i].Button.GetRect();
            box.Position = (box.Position + content.Position) / scale;
            box.Size /= scale;
            if (!button.Visible || box.End.Y <= 0 || box.Position.Y >= rows.Size.Y) continue;
            if (saved && i == selected.Count)
            {
                float offset = box.Position.Y;
                rows.Text(zh ? "未启用" : "Inactive", 0, offset + 31, 143, 20, theme.Bold, Muted);
                if (zh) rows.Text("// INACTIVE", 78, offset + 31, 160, 13, theme.Label, Muted);
                rows.DrawLine(new(0, offset + 61), new(box.Size.X, offset + 61), Rule);
                box = box.GrowSide(Side.Top, -CustomLayout.Divider);
            }
            float y = box.GetCenter().Y;
            if (HoveredEffect == button || button.IsTicked)
                rows.DrawRect(box, HoveredEffect == button ? Recess : Raised);
            if (ReadOnlyRules && button.IsTicked)
            {
                rows.DrawRect(new(15, y - 16, 32, 32), Ink);
                rows.Check(new(31, y), Paper);
            }
            else rows.Tick(new(31, y), button.IsTicked, button.IsEnabled);
            rows.DrawTextureRect(effect.Icon, new(70, y - 32, 65, 65), false);
            rows.Text(effect.Name, 160, y - 16, box.Size.X - 169, 25, theme.Bold, effect.Bad ? Bad : Good);
            float room = box.Size.X - 172;
            if (theme.Body.GetStringSize(effect.Description, fontSize: 20).X <= room)
                rows.Text(effect.Description, 160, y + 17, room, 20, theme.Body, KeyFill);
            else
                rows.Paragraph(effect.Description, new(160, y, room, 49), 19, KeyFill);
            if (saved && !button.IsTicked) rows.DrawRect(box, new Color(Sheet, .25f));
            rows.DrawLine(new(0, box.End.Y), box.End, Rule);
        }
        var thumb = page.Thumb(lastRowEnd / scale, -content.Position.Y / scale);
        if (thumb.HasArea())
        {
            rows.DrawRect(new(924, 10, 4, 780), Rule);
            thumb.Position -= page.List.Position;
            rows.DrawRect(thumb, Ink);
        }
        rows.DrawRect(new(0, 798, 928, 2), Ink);
    }

    protected void OptionLabel(string cn, string en, float y, float inset)
    {
        float x = Page.Stage.Position.X;
        canvas.Text(zh ? cn : en, x, y, zh ? inset - 10 : 360, 25, theme.Bold);
        if (zh) canvas.Text("// " + en.ToUpperInvariant(), x + inset, y + 3, 240, 13, theme.Label, Muted);
    }

    protected void PaintCommands(string note, bool cancel, bool waiting, bool multiplayer, Control? random, ButtonState startState)
    {
        var box = Page.Random;
        var startBox = Page.Start;
        float y = box.GetCenter().Y;
        float left = layout.Left + (cancel ? 378 : 304);
        canvas.DrawArc(new(left, y), 10, 0, Mathf.Tau, 32, Rule, 1.5f, true);
        canvas.Text("i", left - 10, y, 20, 15, theme.Number, Paper, Center);
        canvas.Text(note, left + 27, y, box.Position.X - left - 105, 18, theme.Body, new Color("ccccca"));
        if (waiting)
        {
            string text = zh ? "正在等待其他玩家" : "Waiting for other players…";
            float edge = startBox.End.X - theme.Bold.GetStringSize(text, fontSize: 23).X - 60;
            for (int i = 0; i < 5; i++)
                canvas.DrawLine(new(edge + i * 8, y + 6), new(edge + i * 8 + 7, y - 6), Yellow, 4, true);
            canvas.Text(text, box.Position.X, y, startBox.End.X - box.Position.X, 23, theme.Bold, Paper, HorizontalAlignment.Right);
            return;
        }
        if (random != null)
        {
            PaintRandom(box);
            canvas.KeyHint(random.GetNodeOrNull<Control>("HotkeyIcon"), box.Position.X - 62, y - 21);
        }
        canvas.Embark(startBox, startState, start.IsEnabled, zh, multiplayer,
            multiplayer ? null : zh ? "开始游戏" : "Embark", checkmark: multiplayer);
        canvas.KeyHint(start.GetNodeOrNull<Control>("%HotkeyIcon"), startBox.End.X + 12, y - 21);
    }
}
