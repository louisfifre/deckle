using Deckle.Lighting;

namespace Deckle.Lighting.Ambient;

// The single quantisation, with a black latch per key (a light id). A lamp
// turns off at one level and a value that hovers around it would switch
// the lamp on and off, so under a shadow-crushing curve a steady dark but
// non-black frame could flicker. The latch splits that level in two : a
// lit key goes black only below EnterBlack, a black key lights again only
// above LeaveBlack, and while lit the brightest channel never goes under
// one byte step (1/255).
//
// The band and the step are counted in byte steps on purpose, although the
// output has 16 bits per channel since 2026-12-06 : they are the levels the
// near-black behaviour was tuned on at the lamps, and the finer output
// changes nothing under them.
//
// An exactly black source smooths down to 0 and always ends black. With
// the floor on, values never come near this band.
//
// Not thread-safe : the push loop is its only caller.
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
