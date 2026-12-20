namespace SpireSelect;

// The native tween owns the clock. No extra time is added to either side of a load.
internal static class TransitionMotion
{
    internal static float Ramp(float value, float start, float end)
    {
        float t = Math.Clamp((value - start) / (end - start), 0, 1);
        return t * t * (3 - 2 * t);
    }

    // Return the fraction of the viewport behind the shutter. The menu uses a cubic
    // fade, rooms use a linear reveal. Room exits in fast mode already ease out.
    internal static float Coverage(float threshold, float simple, bool room, bool opening, bool fast, float duration)
    {
        if (!float.IsFinite(threshold) || !float.IsFinite(simple) || !float.IsFinite(duration) || duration <= 0) return 0;
        threshold = Math.Clamp(threshold, 0, 1);
        simple = Math.Clamp(simple, 0, 1);
        if (!opening)
        {
            if (room && threshold >= .99999f) return 1; // EnterAct may follow a closed character transition.
            if (room) return fast ? simple : Ramp(simple, .12f, .78f);
            return Ramp(threshold, .42f, .92f);
        }
        if (room) return fast ? Ramp(simple, .05f, 1) : Ramp(simple, .46f, .96f);
        float elapsed = MathF.Cbrt(1 - threshold);
        return 1 - Ramp(elapsed, .72f - Math.Min(.52f, .4f / duration), .72f);
    }

    internal static float Caption(float heldSeconds) => Ramp(heldSeconds, .18f, .32f);

    // The leading edge is a single stepped cut, with both ends beyond the viewport at rest.
    internal static float Edge(float height, float coverage, bool opening) =>
        height * (opening ? coverage : 1 - coverage) * 1.18f - height * .09f;
}
