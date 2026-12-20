using Godot;
using MegaCrit.Sts2.Core.Nodes;

namespace SpireSelect;

// Observe the native overlay as a child. Leave the game's shader, tweens and input blocker intact.
internal sealed class TransitionView(NTransition screen, ColorRect simple, Action stop) : IDisposable
{
    internal NTransition Screen => screen;
    private readonly SceneTree tree = screen.GetTree();
    private readonly Control canvas = new() { Name = "SpireShutter", MouseFilter = Control.MouseFilterEnum.Ignore };
    private static readonly StringName Threshold = new("threshold");
    private Task task = Task.CompletedTask;
    private bool room, opening, startup, zh, fast, failed;
    private float duration;
    private ulong? coveredSince;
    private float caption;

    internal void Attach()
    {
        screen.AddChild(canvas);
        canvas.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        canvas.Draw += Paint;
        canvas.TreeExiting += stop;
        tree.ProcessFrame += Tick;
    }

    internal void Start(Task nativeTask, bool isRoom, bool reveal, float seconds, bool boot, bool chinese, bool rapid)
    {
        task = nativeTask;
        room = isRoom;
        opening = reveal;
        duration = seconds;
        startup = boot;
        zh = chinese;
        fast = rapid;
        canvas.QueueRedraw();
    }

    private void Tick()
    {
        try
        {
            if (failed || !screen.IsVisibleInTree() || !GodotObject.IsInstanceValid(simple) ||
                task.IsFaulted || task.IsCanceled || (task.IsCompleted && (opening || startup)) || !ButtonPatch.Motion)
            {
                stop();
                return;
            }
            canvas.QueueRedraw();
        }
        catch (Exception e) { stop(); GD.PushWarning($"[Endfield-UI] Transition stopped: {e.GetType().Name}"); }
    }

    private void Paint()
    {
        try
        {
            // Read after the tween update. Never leave a shutter over a transparent native transition.
            if (screen.Material is not ShaderMaterial shader) { failed = true; return; }
            var parameter = shader.GetShaderParameter(Threshold);
            if (parameter.VariantType != Variant.Type.Float) { failed = true; return; }
            float threshold = parameter.AsSingle();
            float alpha = simple.Modulate.A;
            if (!opening && task.IsCompleted && Math.Max(threshold, alpha) < .001f) { failed = true; return; }
            float amount = TransitionMotion.Coverage(threshold, alpha, room, opening, fast, duration);
            if (amount <= 0) return;
            ulong now = Time.GetTicksMsec();
            if (!opening && amount >= 1 && (startup || task.IsCompleted)) coveredSince ??= now;
            float wait = coveredSince is { } start ? (now - start) / 1000f : 0;
            if (!opening) caption = TransitionMotion.Caption(wait);
            TransitionPaint.Shutter(canvas, amount, opening, wait, caption, zh);
        }
        catch (Exception e)
        {
            failed = true;
            GD.PushWarning($"[Endfield-UI] Original transition retained: {e.GetType().Name}");
        }
    }

    public void Dispose()
    {
        if (GodotObject.IsInstanceValid(tree)) tree.ProcessFrame -= Tick;
        if (!GodotObject.IsInstanceValid(canvas)) return;
        canvas.Draw -= Paint;
        canvas.TreeExiting -= stop;
        canvas.Hide();
        canvas.QueueFree();
    }
}
