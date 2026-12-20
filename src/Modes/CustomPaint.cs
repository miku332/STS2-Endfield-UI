using Godot;
using MegaCrit.Sts2.Core.Nodes.Screens.CustomRun;
using static SpireSelect.UiTheme;

namespace SpireSelect.Modes;

internal sealed partial class CustomView
{
    protected override bool ReadOnlyRules => Guest;
    protected override Control? HoveredEffect => hot;
    protected override void Backdrop() => PaintStage(party != null, hero?.Button.Character);

    private void PaintCaption()
    {
        if (hero == null) return;
        var p = Page.Stage.Position;
        var key = hero.Button.Character.Title.LocEntryKey;
        if (party != null)
        {
            PaintPartyCaption(hero.Name, key);
            return;
        }
        if (zh && english?.HasEntry(key) == true)
        {
            caption.DrawRect(new(p.X + 39, p.Y + 135, 32, 6), Ink);
            caption.Text(english.GetRawText(key).ToUpperInvariant(), p.X + 85, p.Y + 138, 245, 17, theme.Label);
        }
        caption.Text(hero.Name, p.X + 39, p.Y + (zh ? 196 : 179), 290, 70, theme.Bold);
    }

    protected override void PaintContent()
    {
        canvas.DrawSetTransform(new(layout.Left, layout.Page.Top));
        if (party == null) canvas.MenuHeader(zh, "// CUSTOM MODE", "自定模式", "Custom Mode", zh ? 330 : 399);
        else canvas.MenuHeader(zh, "// CUSTOM MULTIPLAYER", "多人自定模式", "Custom Multiplayer", zh ? 420 : 480);
        PaintHeader(Guest, modifierHint);
        party?.Paint(canvas, Page, zh);
        PaintHeroes();
        PaintOptions();
    }

    private void PaintHeroes()
    {
        int count = heroes.Count(h => h.Button.Visible), index = 0;
        foreach (var choice in heroes)
        {
            if (!choice.Button.Visible) continue;
            var box = Page.Hero(index++, count);
            bool active = choice == hero, hover = choice.Button == hot;
            canvas.Cut(box, active ? Yellow : hover ? Raised : Bar, 12);
            if (choice.Icon.Texture is { } icon)
            {
                float pad = active ? 4 : 0;
                var dest = new Rect2(box.Position + Vector2.One * pad, new(box.Size.X - 2 * pad, 96 - pad));
                var source = icon.GetSize();
                var region = dest.Size * Math.Min(source.X / dest.Size.X, source.Y / dest.Size.Y);
                canvas.DrawTextureRectRegion(icon, dest, new((source - region) * new Vector2(.5f, .42f), region), Colors.White);
            }
            string name = choice.Button.IsLocked ? zh ? "未解锁" : "Locked" : choice.Name;
            canvas.Text(name, box.Position.X + 5, box.Position.Y + 113, box.Size.X - 10, 18, theme.Bold,
                active || hover ? Ink : Paper, Center);
        }
    }

    private void PaintOptions()
    {
        float x = Page.Stage.Position.X;
        float top = layout.Page.Top;
        canvas.DrawRect(new(x, top + 667, 760, 3), Ink);
        if (ascension.Visible)
        {
            float y = Page.Arrow(false).GetCenter().Y;
            var info = difficulty.GetParsedText().Split('\n', 2);
            if (levelInfo && info.Length == 2)
                canvas.Paragraph(info[1].Trim(), new(x, y - 26, 350, 55), 18, Muted);
            else
                OptionLabel("进阶等级", "Ascension", y, 117);
            if (Guest)
            {
                canvas.Text($"{ascension.Ascension:00}   {info[0]}", x + 425, y, 335, 23, theme.Bold, Ink, HorizontalAlignment.Right);
            }
            else
            {
                canvas.Text(ascension.Ascension.ToString("00"), x + 492, y, 62, 32, theme.Number, Ink, Center);
                canvas.Text(info[0], x + 564, y, 129, 22, theme.Bold, Ink, Center);
                foreach (bool right in new[] { false, true })
                {
                    var button = right ? next : previous;
                    var box = Page.Arrow(right);
                    var c = box.GetCenter();
                    int d = right ? 1 : -1;
                    bool enabled = button.Visible && button.IsEnabled;
                    canvas.Cut(box, hot == button ? Yellow : Recess, 12);
                    canvas.DrawPolyline([c + new Vector2(-4*d,-9), c + new Vector2(5*d,0), c + new Vector2(-4*d,9)],
                        enabled ? Ink : Rule, 3, true);
                }
                canvas.KeyHint(ascension.GetNodeOrNull<Control>("%LeftTabIcon"), x + 364, y - 21);
                canvas.KeyHint(ascension.GetNodeOrNull<Control>("%RightTabIcon"), x + 767, y - 21);
            }
            canvas.DrawLine(new(x, top + 755), new(x + 760, top + 755), Rule);
        }
        var field = Page.Mode;
        OptionLabel("游戏模式", "Game mode", field.GetCenter().Y, 117);
        if (Guest) canvas.Text(modeName.Text, field.Position.X, field.GetCenter().Y, 335, 21, theme.Bold, Ink, HorizontalAlignment.Right);
        else
        {
            canvas.Cut(field, hot == mode ? Yellow : Recess, 12);
            canvas.Text(modeName.Text, field.Position.X + 20, field.GetCenter().Y, 261, 21, theme.Bold);
        }
        if (!Guest && mode.Visible && mode.IsEnabled)
        {
            var m = field.GetCenter() + new Vector2(136, 0);
            int d = popup.Visible ? -4 : 4;
            canvas.DrawPolyline([m + new Vector2(-9,-d), m + new Vector2(0,d), m + new Vector2(9,-d)], Ink, 3, true);
        }
        canvas.DrawLine(new(x, top + 842), new(x + 760, top + 842), Rule);
        OptionLabel("种子", "Seed", Page.Seed.GetCenter().Y, 67);
        if (Guest)
        {
            var value = string.IsNullOrEmpty(seed.Text) ? zh ? "随机" : "Random" : seed.Text;
            canvas.Text(value, Page.Seed.Position.X, Page.Seed.GetCenter().Y, 335, 21, theme.Bold, Ink, HorizontalAlignment.Right);
        }
        else canvas.DrawRect(new(Page.Seed.Position.X, Page.Seed.End.Y, 335, 2), seed.HasFocus() ? Ink : Rule);
        canvas.DrawLine(new(x, top + 928), new(x + 760, top + 928), Rule);
    }

    private void PaintMenu()
    {
        if (!popup.IsVisibleInTree()) return;
        var area = Area(popup);
        menu.DrawRect(area, Ink);
        foreach (var item in items.GetChildren().OfType<NCustomGameModeDropdownItem>())
        {
            if (!item.Visible || item.IsQueuedForDeletion()) continue;
            var box = Area(item).Intersection(area);
            if (!box.HasArea()) continue;
            bool current = item.GameMode == mode.SelectedGameMode;
            bool hover = directional ? item.HasFocus() : box.HasPoint(menu.GetLocalMousePosition());
            menu.DrawRect(box, current ? Yellow : hover ? KeyFill : Ink);
            menu.Text(item.Text, box.Position.X + 19, box.GetCenter().Y, box.Size.X - 38, 21, theme.Bold, current ? Ink : Paper);
        }
    }

    protected override void PaintFooterContent()
    {
        party?.PaintCancel(canvas, Page, zh);
        PaintCommands(disclaimer.Text.TrimStart('*', ' '), party?.Unready.IsEnabled == true, party?.Waiting == true,
            party != null, Guest ? null : random, startState);
    }

    protected override void PaintRandom(Rect2 box)
    {
        canvas.Cut(box, randomState.Sweep > .5f ? Yellow : KeyFill, 16);
        var color = !random.IsEnabled ? Rule : randomState.Sweep > .5f ? Ink : Paper;
        canvas.DrawSetTransform(box.Position + new Vector2(25, randomState.Pressed ? 3 : 0));
        canvas.DrawPolyline([new(0,26),new(7,26),new(25,46),new(32,46)], color, 2.6f, true);
        canvas.DrawPolyline([new(0,46),new(7,46),new(13,40)], color, 2.6f, true);
        canvas.DrawPolyline([new(19,32),new(25,26),new(32,26)], color, 2.6f, true);
        foreach (int line in new[] { 26, 46 })
            canvas.DrawPolyline([new(26,line-6),new(32,line),new(26,line+6)], color, 2.6f, true);
        if (zh) canvas.Text("RANDOMIZE", 60, 21, 120, 12, theme.Label, color);
        canvas.Text(zh ? "随机化" : "Randomize", 60, zh ? 45 : 36, 120, 25, theme.Bold, color);
        canvas.DrawSetTransform(Vector2.Zero);
    }
}
