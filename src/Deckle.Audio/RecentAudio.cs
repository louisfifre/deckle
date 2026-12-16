namespace Deckle.Audio;

// The last seconds a live microphone heard, at 16 kHz mono: the take the voice
// meter keeps for playback and the level check. Older samples fall off as new
// ones arrive, so a meter left on holds no more than its capacity. Not
// thread-safe: the caller holds its own lock.
public sealed class RecentAudio(int capacity)
{
    private readonly float[] _ring = new float[capacity];
    private int _next;
    private int _count;

    public void Append(ReadOnlySpan<float> samples)
    {
        if (samples.Length > _ring.Length) samples = samples[^_ring.Length..];
        foreach (float sample in samples)
        {
            _ring[_next] = sample;
            _next = (_next + 1) % _ring.Length;
        }
        _count = Math.Min(_ring.Length, _count + samples.Length);
    }

    public float[] ToArray()
    {
        var take = new float[_count];
        int start = (_next - _count + _ring.Length) % _ring.Length;
        for (int i = 0; i < _count; i++) take[i] = _ring[(start + i) % _ring.Length];
        return take;
    }

    public void Clear()
    {
        _next = 0;
        _count = 0;
    }
}
