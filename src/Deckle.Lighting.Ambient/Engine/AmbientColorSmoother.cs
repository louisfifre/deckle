namespace Deckle.Lighting.Ambient;

// Temporal smoothing of the tuned colour : one exponential moving
// average per key (a light id), in float on
// the encoded channels. Damps small frame-to-frame jitter (moving
// highlights in a dark scene) without dulling real cuts.
//
// The change threshold (AmbientSettings.ChangeThreshold) acts here, on
// the colour the average aims at, never on the average itself. A picture
// change smaller than the threshold keeps the previous aim; a larger one
// becomes the new aim, and the average glides to it at full resolution.
// The lights therefore stay still on a still picture and a fade reaches
// them as a glide on every tick, never as steps of the threshold's size
// (Louis, 2026-12-06: with the threshold on the smoothed colour, a slow
// fade arrived as jumps of 8 byte steps). The threshold counts the sum of
// absolute channel deltas in byte steps, on the 0-765 scale ; 0 aims at
// every change, and exact black is always adopted, so a lamp can always
// turn off whatever the threshold.
//
// The stored SmoothingAlpha is the step for one 1/15 s tick ; the
// smoother applies it over the measured time since the previous tick
// (AmbientPushCadence.AdaptSmoothingAlpha), so the wall-clock response
// is the same at any push rate and across skipped ticks. A key seen for
// the first time, or reset, adopts its target (no fade-in from black).
//
// The state stays in [0, 1] and finite : a NaN channel in the target
// counts as 0 and a NaN alpha turns smoothing off, so one bad tick
// never poisons the trail.
//
// Not thread-safe : the push loop is its only caller.
internal sealed class AmbientColorSmoother
{
    private readonly Dictionary<string, SrgbColor> _states = new();
    private readonly Dictionary<string, SrgbColor> _aims = new();

    public SrgbColor Smooth(
        string key, SrgbColor target, double referenceAlpha, double dtSeconds, int threshold = 0)
    {
        target = new SrgbColor(Sanitize(target.R), Sanitize(target.G), Sanitize(target.B));
        target = Aim(key, target, threshold);
        float alpha = (float)AmbientPushCadence.AdaptSmoothingAlpha(referenceAlpha, dtSeconds);
        SrgbColor next = _states.TryGetValue(key, out var state) && alpha < 1f
            ? new SrgbColor(
                alpha * target.R + (1f - alpha) * state.R,
                alpha * target.G + (1f - alpha) * state.G,
                alpha * target.B + (1f - alpha) * state.B)
            : target;
        _states[key] = next;
        return next;
    }

    public void Reset(string key)
    {
        _states.Remove(key);
        _aims.Remove(key);
    }

    public void Clear()
    {
        _states.Clear();
        _aims.Clear();
    }

    private SrgbColor Aim(string key, SrgbColor target, int threshold)
    {
        if (!target.IsBlack && _aims.TryGetValue(key, out var aim))
        {
            float byteSteps = (Math.Abs(target.R - aim.R)
                             + Math.Abs(target.G - aim.G)
                             + Math.Abs(target.B - aim.B)) * 255f;
            if (byteSteps < threshold)
                return aim;
        }
        _aims[key] = target;
        return target;
    }

    private static float Sanitize(float channel)
        => float.IsNaN(channel) ? 0f : Math.Clamp(channel, 0f, 1f);
}
