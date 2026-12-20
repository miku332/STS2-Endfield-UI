using Godot;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.Settings;
using static SpireSelect.UiTheme;

namespace SpireSelect.Settings;

internal sealed partial class SettingsView
{
    private sealed record Row(NSettingsPanel Panel, Control Line, RichTextLabel Caption, Control Option,
        Label? Value, NSlider? Slider, NButton? Previous, NButton? Next, Dropdown? Menu);
    private sealed record Dropdown(NSettingsDropdown Button, Control Anchor, Control Popup,
        Label Value, Control? Skin, Action? RefreshBar)
    {
        public ChoiceFrame? LastFrame;
    }
    private readonly List<Row> rows = [];
    private readonly List<Dropdown> menus = [];
    private Control options = null!;
    private readonly HashSet<Control> styled = [];
    private bool PopupOpen => menus.Any(d => d.Popup.IsVisibleInTree());
    private int optionHash;

    private void Minimum(Control node, Vector2 min)
    {
        var original = node.CustomMinimumSize;
        restore.Remember(node, () => node.CustomMinimumSize = original);
        node.CustomMinimumSize = min;
    }

    private void BindPanel(NSettingsPanel panel)
    {
        restore.Geometry(panel);
        var list = panel.Content;
        if (panel == panels[3]) StyleBindings(list);
        // Native scrolling runs after ProcessFrame. Invalidate on the actual move, even on its last frame.
        bool aligning = false;
        void Moved()
        {
            if (disposed || aligning || active < 0 || panels[active] != panel) return;
            aligning = true;
            try { AlignList(panel); }
            catch (Exception error) { Fail(error); }
            finally { aligning = false; }
        }
        panel.ItemRectChanged += Moved;
        panel.VisibilityChanged += options.QueueRedraw;
        list.SortChildren += options.QueueRedraw;
        restore.Remember(panel, () =>
        {
            panel.ItemRectChanged -= Moved;
            panel.VisibilityChanged -= options.QueueRedraw;
        });
        restore.Remember(list, () => list.SortChildren -= options.QueueRedraw);
        foreach (var item in list.GetChildren().OfType<Control>())
        {
            // Preserve binding conflict colors, controller textures and Steam Input notices.
            if (panel == panels[3] && item.Name != "KeyboardOnlyMode") continue;
            if (item is ColorRect && item.CustomMinimumSize.Y <= 2) { restore.Fade(item); continue; }
            var content = item.GetNodeOrNull<Control>("ContentRow") ?? item;
            var controls = content.GetChildren().OfType<Control>().ToArray();
            var caption = controls.OfType<RichTextLabel>().FirstOrDefault();
            var option = controls.FirstOrDefault(c => c is NButton or NDropdownPositioner or NPaginator or NSettingsSlider);
            // Only replace a known label/control pair. Extra editors keep their own drawing and events.
            if (controls.Length != 2 || caption == null || option == null) continue;
            if (option is NDropdownPositioner && item.Name.ToString() is not
                ("LanguageLine" or "DisplaySelection" or "WindowedResolution" or "AspectRatio")) continue;
            var menu = option is NDropdownPositioner ? BindMenu(panel, item.Name.ToString(), option) : null;
            var label = option switch
            {
                NPaginator => option.GetNodeOrNull<Label>("LabelContainer/Mask/Label"),
                NTickbox => null,
                NButton => option.GetNodeOrNull<Label>("Label"),
                _ => menu?.Value
            };
            var slider = option.GetNodeOrNull<NSlider>("Slider");
            var previous = option.GetNodeOrNull<NButton>("LeftArrow");
            var next = option.GetNodeOrNull<NButton>("RightArrow");
            if (option is NPaginator && (previous == null || next == null || label == null) ||
                option is NSettingsSlider && slider == null ||
                option is NButton and not NTickbox && label == null) continue;
            rows.Add(new(panel, item, caption, option, label, slider, previous, next, menu));
            styled.Add(item);
            Minimum(item, new(item.CustomMinimumSize.X, Math.Max(69, item.CustomMinimumSize.Y)));
            restore.Fade(item);
        }
    }

    private void AlignList(NSettingsPanel panel)
    {
        // Keep drawing and native hit targets together during a fast drag or a content shrink.
        var y = SettingsLayout.ScrollY(panel.Position.Y, panel.Size.Y, clip.Size.Y);
        if (panel.Position.X != 0 || panel.Position.Y != y) panel.Position = new(0, y);
        options.QueueRedraw();
    }

    private void StyleBindings(VBoxContainer list)
    {
        foreach (var entry in list.GetChildren().OfType<NInputSettingsEntry>())
        {
            var bg = entry.GetNode<ColorRect>("Bg");
            var color = bg.Color;
            restore.Remember(bg, () => bg.Color = color);
            bg.Color = Yellow;
        }
        var button = list.GetNode<NButton>("HBoxContainer/ResetToDefaultButton");
        var text = button.GetNode<Label>("ResetLabel");
        restore.Fade(button.GetNode<Control>("Image"));
        restore.Fade(text);
        var layer = Layer(button, c =>
        {
            var box = new Rect2(Vector2.Zero, button.Size);
            bool hot = directional ? button.HasFocus() : box.HasPoint(button.GetLocalMousePosition());
            c.Cut(box, hot ? Yellow : KeyFill);
            c.Text(text.Text, 12, box.GetCenter().Y, box.Size.X - 24, 22, Shared.Bold,
                hot ? Ink : Paper, HorizontalAlignment.Center);
        }, "ResetBindings");
        button.MouseEntered += layer.QueueRedraw;
        button.MouseExited += layer.QueueRedraw;
        button.FocusEntered += layer.QueueRedraw;
        button.FocusExited += layer.QueueRedraw;
        restore.Remember(button, () =>
        {
            button.MouseEntered -= layer.QueueRedraw;
            button.MouseExited -= layer.QueueRedraw;
            button.FocusEntered -= layer.QueueRedraw;
            button.FocusExited -= layer.QueueRedraw;
        });
    }

    private void StyleToast(Control toast)
    {
        // Keep the original timer and fade. Shift only the rendered message clear of the volume control.
        var label = toast.GetNode<RichTextLabel>("Label");
        var tint = toast.SelfModulate;
        restore.Remember(toast, () => toast.SelfModulate = tint);
        toast.SelfModulate = Colors.Transparent;
        restore.Fade(label);
        foreach (var control in new Control[] { toast, label })
        {
            var filter = control.MouseFilter;
            restore.Remember(control, () => control.MouseFilter = filter);
            control.MouseFilter = Control.MouseFilterEnum.Ignore;
        }
        var layer = Layer(toast, c =>
        {
            if (toast.Position.Y >= screen.Size.Y) return;
            string text = label.GetParsedText();
            if (string.IsNullOrWhiteSpace(text)) return;
            var box = new Rect2(0, -86, toast.Size.X, 64);
            c.Cut(box, Bar);
            c.DrawRect(new(0, -86, 6, 64), Yellow);
            c.Text(text, 20, -54, box.Size.X - 40, 23, Shared.Bold, Paper, HorizontalAlignment.Center);
        }, "SettingsMessage");
        toast.ItemRectChanged += layer.QueueRedraw;
        restore.Remember(toast, () => toast.ItemRectChanged -= layer.QueueRedraw);
    }

    private Dropdown BindMenu(NSettingsPanel panel, string name, Control anchor)
    {
        var button = panel.GetNode<NSettingsDropdown>(name switch
        {
            "LanguageLine" => "LanguageDropdown",
            "DisplaySelection" => "DisplayDropdown",
            "WindowedResolution" => "ResolutionDropdown",
            "AspectRatio" => "AspectRatioDropdown",
            _ => throw new InvalidOperationException(name)
        });
        var current = button.GetNode<Control>("Container/CurrentOption");
        var label = current.GetNode<Label>("Label");
        var popup = button.GetNode<Control>("Container/DropdownContainer");
        var items = popup.GetNode<VBoxContainer>("VBoxContainer");
        var bg = popup.GetNode<ColorRect>("ColorRect");
        var color = bg.Color;
        restore.Remember(bg, () => bg.Color = color);
        bg.Color = Ink;
        restore.Fade(current);
        restore.Fade(button.GetNode<Control>("Container/Arrow"));
        restore.Fade(button.GetNode<Control>("SelectionReticle"));
        restore.Geometry(button);
        restore.Geometry(popup);
        Minimum(anchor, new(394, 64));
        button.Size = new(394, 64);
        popup.Size = new(394, popup.Size.Y);
        popup.Position = new(0, 60);
        Control? skin = null;
        // Languages include inline warning images and scripts outside the UI font range.
        if (button is not NLanguageDropdown)
        {
            restore.Fade(items);
            skin = Layer(popup, c => PaintChoices(c, items, label, button is NAspectRatioDropdown),
                "ChoiceSkin", items.GetIndex() + 1);
            // Scrolling and repopulation can finish after ProcessFrame, even with a stationary pointer.
            items.ItemRectChanged += skin.QueueRedraw;
            items.SortChildren += skin.QueueRedraw;
            restore.Remember(items, () =>
            {
                items.ItemRectChanged -= skin.QueueRedraw;
                items.SortChildren -= skin.QueueRedraw;
            });
            popup.VisibilityChanged += skin.QueueRedraw;
            restore.Remember(popup, () => popup.VisibilityChanged -= skin.QueueRedraw);
            if (popup.GetNodeOrNull<Control>("Scrollbar") is { } bar)
            {
                bar.VisibilityChanged += skin.QueueRedraw;
                restore.Remember(bar, () => bar.VisibilityChanged -= skin.QueueRedraw);
            }
        }
        var menu = new Dropdown(button, anchor, popup, label, skin, AttachDropdownBar(popup));
        menus.Add(menu);
        return menu;
    }

    private Action? AttachDropdownBar(Control popup)
    {
        if (popup.GetNodeOrNull<NDropdownScrollbar>("Scrollbar") is not { } bar ||
            bar.GetNodeOrNull<Control>("Track") is not { } track ||
            bar.GetNodeOrNull<NinePatchRect>("Train") is not { } grip) return null;
        restore.Fade(track);
        // The dropdown moves Train directly and scales the whole popup, including its input area.
        return DarkScrollbar.Attach(bar, grip, restore,
            () => SettingsLayout.TrainRatio(grip.Position.Y, grip.Size.Y, bar.Size.Y),
            () => bar.hasControl, Fail, SettingsLayout.TrainInset);
    }

    private void AlignDropdowns()
    {
        foreach (var d in menus)
        {
            if (!d.Button.IsVisibleInTree()) continue;
            if (!d.Button.GlobalPosition.IsEqualApprox(d.Anchor.GlobalPosition))
                d.Button.GlobalPosition = d.Anchor.GlobalPosition;
            if (!d.Popup.Visible) continue;
            d.RefreshBar?.Invoke();
            float top = (d.Button.GlobalPosition.Y - clip.GlobalPosition.Y) / layout.Page.Scale;
            float available = clip.Size.Y - top - 60;
            bool above = available < d.Popup.Size.Y && top > available;
            float scale = SettingsLayout.PopupScale(d.Popup.Size.Y, above ? top : available);
            var position = new Vector2(0, above ? -d.Popup.Size.Y * scale : 60);
            if (!Mathf.IsEqualApprox(d.Popup.Scale.Y, scale)) d.Popup.Scale = new(1, scale);
            if (!d.Popup.Position.IsEqualApprox(position)) d.Popup.Position = position;
        }
    }

    private void UpdateOptions(NSettingsPanel panel)
    {
        var hash = new HashCode();
        hash.Add(active); hash.Add(mouse); hash.Add(directional); hash.Add(panel.Position);
        var focus = screen.GetViewport().GuiGetFocusOwner();
        hash.Add(focus);
        foreach (var row in rows)
        {
            if (row.Panel != panel) continue;
            hash.Add(row.Line.Visible); hash.Add(row.Line.Position); hash.Add(row.Option.Size);
            string? value = row.Value?.Text;
            hash.Add(row.Option.GlobalPosition); hash.Add(row.Caption.Text); hash.Add(value);
            hash.Add(Enabled(row)); hash.Add(row.Slider?.Value); hash.Add(row.Previous?.IsEnabled);
            hash.Add(row.Next?.IsEnabled); hash.Add(row.Menu?.Popup.Visible);
            if (row.Option is NTickbox tick) hash.Add(tick.IsTicked);
            if (row.Menu is { Popup.Visible: true, Skin: { } skin } menu)
            {
                var frame = new ChoiceFrame(menu.Popup.Size, directional ? Vector2.Zero : skin.GetLocalMousePosition(),
                    directional, directional ? focus?.GetInstanceId() ?? 0 : 0, value);
                if (menu.LastFrame != frame) skin.QueueRedraw();
                menu.LastFrame = frame;
            }
        }
        int key = hash.ToHashCode();
        if (key != optionHash) options.QueueRedraw();
        optionHash = key;
    }

    private static bool Enabled(Row row) => row.Menu?.Button.IsEnabled ??
        (row.Option is not NClickableControl button || button.IsEnabled);

    private void PaintOptions(Control c)
    {
        if (active < 0 || active >= stock.Length || !panels[active].Visible) return;
        var panel = panels[active];
        var contentOrigin = panel.Position + panel.Content.Position;
        var toLocal = c.GetGlobalTransform().AffineInverse();
        // Native custom rows generally use light text. Include late additions, but leave bindings alone.
        if (panel != panels[3])
        {
            foreach (var item in panel.Content.GetChildren().OfType<Control>())
            {
                if (!item.Visible || styled.Contains(item) || item.Size.Y < 8) continue;
                var bounds = SettingsLayout.RowBounds(item.GetRect(), contentOrigin);
                if (SettingsLayout.InView(bounds, c.Size.Y)) c.DrawRect(bounds, Bar);
            }
        }
        var point = layout.List.HasPoint(mouse) ? c.GetLocalMousePosition() : new Vector2(-1, -1);
        foreach (var row in rows)
        {
            if (row.Panel != panel || !row.Line.Visible || !row.Option.Visible) continue;
            var r = SettingsLayout.RowBounds(row.Line.GetRect(), contentOrigin);
            var band = r.GrowIndividual(0, 9, 0, 9);
            if (!SettingsLayout.InView(band, c.Size.Y)) continue;
            // Some mod buttons live inside an extra HBoxContainer. Include that layout offset.
            var origin = toLocal * row.Option.GlobalPosition;
            var box = new Rect2(origin, row.Option.Size);
            float y = box.GetCenter().Y;
            bool enabled = Enabled(row);
            bool hot = row.Menu?.Popup.Visible == true || (directional ?
                row.Option.HasFocus() || row.Menu?.Button.HasFocus() == true : r.HasPoint(point));
            if (hot || panel == panels[3]) c.DrawRect(band, hot ? Raised : Sheet);
            if (hot) c.DrawRect(new(0, band.Position.Y, 6, band.Size.Y), enabled ? Ink : Rule);
            c.DrawLine(new(0, band.End.Y), new(r.End.X, band.End.Y), new Color(Ink, .18f));
            string title = zh && row.Line.Name == "Modding" ? "模组" : row.Caption.GetParsedText();
            c.Text(title, 22, y, box.Position.X - 146, 26, Shared.Bold,
                enabled ? Ink : new Color("898987"));
            if (row.Menu != null)
            {
                c.Choice(new(box.Position.X, box.Position.Y + 4, box.Size.X, 56), row.Menu.Value.Text,
                    enabled, row.Menu.Popup.Visible);
            }
            else if (row.Option is NTickbox tick)
            {
                c.Tick(new(box.End.X - 26, y), tick.IsTicked, enabled);
            }
            else if (row.Slider != null)
            {
                c.Text($"{row.Slider.Value:0}%", box.Position.X - 125, y, 92, 25, Shared.Number, Ink, HorizontalAlignment.Right);
                c.Slider(box, (float)row.Slider.Ratio, false, hot);
            }
            else if (row.Previous != null && row.Next != null)
            {
                foreach (var arrow in new[] { row.Previous, row.Next })
                {
                    var area = new Rect2(box.Position + arrow.Position, arrow.Size);
                    c.Arrow(area.GetCenter(), arrow == row.Previous ? -1 : 1, arrow.IsEnabled, area.HasPoint(point));
                }
                c.Text(row.Value!.Text, box.Position.X + 54, y, box.Size.X - 108, 25, Shared.Bold, Ink, HorizontalAlignment.Center);
            }
            else if (row.Value != null)
            {
                var rect = new Rect2(box.Position.X, y - 28, box.Size.X, 56);
                c.Cut(rect, enabled ? hot ? Yellow : Bar : Chip);
                c.Text(row.Value.Text, rect.Position.X + 14, y, rect.Size.X - 28, 24, Shared.Bold,
                    !enabled ? Muted : hot ? Ink : Paper, HorizontalAlignment.Center);
            }
        }
    }

    private void PaintChoices(Control c, VBoxContainer items, Label current, bool aspect)
    {
        var parent = items.GetParent<Control>();
        bool scrollable = parent.GetNodeOrNull<Control>("Scrollbar")?.Visible == true;
        var pointer = directional ? Vector2.Zero : c.GetLocalMousePosition();
        var selectedText = current.Text;
        var offset = items.Position;
        var size = parent.Size;
        foreach (var item in items.GetChildren().OfType<NDropdownItem>())
        {
            if (!item.Visible) continue;
            var box = item.GetRect();
            box.Position += offset;
            if (box.End.Y <= 0 || box.Position.Y >= size.Y) continue;
            string text = item.GetNode<Label>("Label").Text;
            bool selected = text == selectedText;
            bool focus = directional ? item.HasFocus() : box.HasPoint(pointer);
            var area = new Rect2(6, box.Position.Y, size.X - (scrollable ? 56 : 12), box.Size.Y);
            var color = selected ? Ink : Paper;
            c.DrawRect(area, selected ? Yellow : focus ? KeyFill : Ink);
            float y = area.GetCenter().Y;
            if (aspect)
            {
                float width = text switch { "4:3" => 19, "16:10" => 23, "16:9" => 25, "21:9" => 33, _ => 26 };
                c.DrawRect(new(44 - width / 2, y - 7, width, 14), color, false, 2);
            }
            c.Text(text, aspect ? 85 : 24, y, area.Size.X - (aspect ? 138 : 79), 24, Shared.Bold, color);
            if (selected) c.Check(new(area.End.X - 29, y), Ink);
            if (focus) c.DrawRect(new(6, box.Position.Y + 5, 4, box.Size.Y - 10), selected ? Ink : Yellow);
        }
    }
}
