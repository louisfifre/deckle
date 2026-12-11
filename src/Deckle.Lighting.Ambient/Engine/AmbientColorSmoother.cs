namespace Deckle.Lighting.Ambient;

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
