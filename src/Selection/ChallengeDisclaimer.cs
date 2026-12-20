using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.Blitz;
using MegaCrit.Sts2.Core.Nodes.Screens.Dread;
using static SpireSelect.UiTheme;

namespace SpireSelect.Selection;

[HarmonyPatch(typeof(NDreadInfoDisclaimer), nameof(NDreadInfoDisclaimer._Ready))]
internal static class DreadDisclaimer
{
    [HarmonyPostfix]
    private static void Show(NDreadInfoDisclaimer __instance)
    {
        if (__instance.GetParent() is NDreadScreen { Lobby: { } lobby } && ScreenPatch.SupportsChallenge(lobby.NetService.Type))
            ChallengeDisclaimer.Attach(__instance);
    }
}

[HarmonyPatch(typeof(NBlitzInfoDisclaimer), nameof(NBlitzInfoDisclaimer._Ready))]
internal static class BlitzDisclaimer
{
    [HarmonyPostfix]
    private static void Show(NBlitzInfoDisclaimer __instance)
    {
        if (__instance.GetParent() is not NBlitzScreen { Lobby: { } lobby } ||
            !ScreenPatch.SupportsChallenge(lobby.NetService.Type)) return;
        ChallengeDisclaimer.Attach(__instance);
    }
}

internal static class ChallengeDisclaimer
{
    // The native black overlay animates from 0 to .8. Keep that timing, including the
    // first visit delay, and sample only the content behind the dialog.
    private const string Frost = """
        shader_type canvas_item;
        uniform sampler2D behind : hint_screen_texture, repeat_disable, filter_linear_mipmap;
        void fragment() {
            vec3 background = textureLod(behind, SCREEN_UV, 3.1).rgb;
            COLOR = vec4(background * 0.55, clamp(COLOR.a * 1.25, 0.0, 1.0));
        }
        """;

    internal static void Attach(Control popup)
    {
        if (LocManager.Instance?.Language is not ("zhs" or "eng")) return;
        var restore = new Restore();
        try { Mount(popup, restore, LocManager.Instance.Language == "zhs"); }
        catch (Exception error) { Fallback(restore, error); }
    }

    private static void Fallback(Restore restore, Exception error)
    {
        restore.Dispose();
        GD.PushWarning($"[Endfield-UI] Original mode disclaimer retained: {error.GetType().Name}");
    }

    private static void Mount(Control popup, Restore restore, bool zh)
    {
        T Bind<T>(string path) where T : Node => popup.GetNodeOrNull<T>(path) ?? throw new InvalidOperationException(path);
        bool dread = popup is NDreadInfoDisclaimer;
        var rules = dread ? ChallengeRules.ParseDread(Bind<RichTextLabel>("%Description").Text) : ChallengeRules.ReadBlitz();
        var title = Bind<Label>("%Header").Text;
        var caption = new LocString("main_menu_ui", dread ? "DREAD_DISCLAIMER.confirmButton" : "BLITZ_DISCLAIMER.confirmButton").GetFormattedText();
        var bg = Bind<Control>("%Bg");
        var image = Bind<Control>("%Image");
        var button = Bind<NButton>("%ConfirmButton");
        var hint = Bind<Control>("Image/ConfirmButton/HotkeyIcon");
        if (button.GetParent() != image || bg.GetParent() != popup || bg.GetIndex() >= image.GetIndex())
            throw new InvalidOperationException("Unexpected mode dialog hierarchy");

        Control Layer(Control parent, Action<Control> draw)
        {
            var canvas = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
            canvas.Draw += () =>
            {
                try { draw(canvas); }
                catch (Exception error) { Fallback(restore, error); }
            };
            parent.AddChild(canvas);
            restore.Remember(canvas, () => { canvas.Hide(); canvas.QueueFree(); });
            return canvas;
        }

        var copy = new BackBufferCopy { CopyMode = BackBufferCopy.CopyModeEnum.Viewport };
        popup.AddChild(copy);
        restore.Remember(copy, () => { copy.Hide(); copy.QueueFree(); });
        popup.MoveChild(copy, bg.GetIndex());
        var material = bg.Material;
        restore.Remember(bg, () => bg.Material = material);
        bg.Material = new ShaderMaterial { Shader = new Shader { Code = Frost } };
        foreach (var node in new Control[] { image, button })
        {
            var tint = node.SelfModulate;
            restore.Remember(node, () => node.SelfModulate = tint);
            node.SelfModulate = Colors.Transparent;
        }
        if (dread)
        {
            // Keep the ten original ascension descriptions available on the first rule.
            foreach (var path in new[] { "Image/LeftList", "Image/RightList" })
            {
                var list = Bind<Control>(path);
                var visible = list.Visible;
                restore.Remember(list, () => list.Visible = visible);
                list.Hide();
            }
        }
        restore.Fade(Bind<Control>("Image/MarginContainer"));
        restore.Fade(Bind<Control>("Image/ConfirmButton/Label"));
        restore.Geometry(button);
        restore.Geometry(hint);
        var minimum = button.CustomMinimumSize;
        restore.Remember(button, () => button.CustomMinimumSize = minimum);
        button.CustomMinimumSize = Vector2.Zero;
        var panel = Layer(image, c => PaintPanel(c, rules, title, zh));
        image.MoveChild(panel, button.GetIndex());
        if (dread)
        {
            var first = ChallengeLayout.Row(0);
            var target = new Control { Position = first.Position, Size = first.Size, MouseFilter = Control.MouseFilterEnum.Stop };
            panel.AddChild(target);
            var entries = Enumerable.Range(1, 10).Select(i => Bind<RichTextLabel>("%Ascension" + i)).ToArray();
            var details = Layer(panel, c =>
            {
                for (int i = 0; i < entries.Length; i++)
                {
                    float x = i < 5 ? -474 : 878, y = 24 + i % 5 * 140;
                    c.DrawRect(new(x, y, 452, 140), Bar);
                    var parts = entries[i].GetParsedText().Split('\n', 2);
                    c.Text(parts[0], x + 18, y + 26, 416, 22, Shared.Bold, Paper);
                    if (parts.Length > 1) c.Paragraph(parts[1], new(x + 18, y + 49, 416, 82), 19, Paper);
                }
            });
            var input = NControllerManager.Instance;
            details.Visible = input?.IsUsingDirectionalNavigation == true;
            target.MouseEntered += details.Show;
            target.MouseExited += details.Hide;
            if (input != null)
            {
                input.ControllerDetected += details.Show;
                input.MouseDetected += details.Hide;
                restore.Remember(input, () =>
                {
                    input.ControllerDetected -= details.Show;
                    input.MouseDetected -= details.Hide;
                });
            }
        }
        var face = Layer(button, c => PaintButton(c, caption, zh));
        panel.Size = ChallengeLayout.Panel.Size;
        face.Size = ChallengeLayout.Confirm.Size;
        void Align()
        {
            if (popup.Size.X <= 0 || popup.Size.Y <= 0) return;
            var layout = new ChallengeLayout(popup.Size, image.Size);
            panel.Position = layout.PaperBounds.Position;
            face.Scale = panel.Scale = hint.Scale = Vector2.One * layout.Zoom;
            button.Size = layout.ButtonBounds.Size;
            button.PivotOffset = button.Size / 2;
            button.Position = layout.ButtonBounds.Position;
            hint.Position = new Vector2(-62, 9) * layout.Zoom;
        }
        popup.Resized += Align;
        popup.TreeExiting += restore.Dispose;
        restore.Remember(popup, () =>
        {
            popup.Resized -= Align;
            popup.TreeExiting -= restore.Dispose;
        });
        Align();
    }

    private static void PaintPanel(Control c, ChallengeRules rules, string title, bool zh)
    {
        c.DrawRect(ChallengeLayout.Panel, Sheet);
        c.Text(rules.Closing == null ? "// BLITZ MODE" : "// DREAD MODE", 54, 50, 450, 14, Shared.Label, Muted);
        for (int i = 0; i < 12; i++)
            c.DrawLine(new(730 + i * 6, 60), new(736 + i * 6, 49), Ink, 3, true);
        c.Text(title, 54, 96, 748, 51, Shared.Bold);
        c.Paragraph(rules.Intro, new(54, 152, 748, 93), 21);
        c.Text(rules.Heading, 54, 270, 330, 24, Shared.Bold);
        if (zh) c.Text("// RULES", 118, 271, 240, 14, Shared.Label, Muted);
        c.DrawLine(new(54, 302), new(802, 302), Ink, 3);
        for (int i = 0; i < rules.Items.Length; i++)
        {
            var row = ChallengeLayout.Row(i);
            c.Text((i + 1).ToString("00"), row.Position.X, row.GetCenter().Y, 48, 18, Shared.Number, Muted);
            bool details = rules.Closing != null && i == 0;
            c.Text(rules.Items[i], row.Position.X + 60, row.GetCenter().Y, row.Size.X - (details ? 186 : 60), 22, Shared.Body);
            if (details) c.Text(zh ? "进阶详情" : "Ascensions", 686, row.GetCenter().Y, 116, 16, Shared.Bold, Muted, HorizontalAlignment.Right);
            c.DrawLine(new(row.Position.X, row.End.Y), row.End, Rule);
        }
        if (rules.Closing != null) c.Text(rules.Closing, 54, 586, 748, 22, Shared.Bold);
        c.DrawRect(ChallengeLayout.Footer, Bar);
    }

    private static void PaintButton(Control c, string caption, bool zh)
    {
        c.Cut(new(Vector2.Zero, ChallengeLayout.Confirm.Size), Yellow, 12);
        if (zh) c.Text("CONFIRM", 6, 17, 106, 11, Shared.Label, Ink, HorizontalAlignment.Center);
        c.Text(caption, 6, zh ? 40 : 33, 106, 23, Shared.Bold, Ink, HorizontalAlignment.Center);
        c.Check(new(152, 33), Ink);
    }
}
