using Deckle.Lighting;

namespace Deckle.Lighting.Ambient;

internal sealed class AmbientBlackLatch
{
    internal const float EnterBlack = 0.25f / 255f;
    internal const float LeaveBlack = 0.75f / 255f;
    private const float OneStep = 1f / 255f;

    private readonly Dictionary<string, bool> _lit = new();

    public LightColor Quantize(string key, SrgbColor color)
    {
        float max = color.Max;
        bool lit = _lit.TryGetValue(key, out bool wasLit)
            ? wasLit ? max >= EnterBlack : max > LeaveBlack
            : max >= EnterBlack;
        _lit[key] = lit;

        if (!lit) return LightColor.Black;

        return max < OneStep
            ? color.Scale(OneStep / max).Quantize()
            : color.Quantize();
    }

    public void Reset(string key) => _lit.Remove(key);

    public void Clear() => _lit.Clear();
}
