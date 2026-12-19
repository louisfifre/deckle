namespace Deckle.Audio.Internal;

internal sealed class FloatTakeBuffer(int initialCapacity, bool retain = true)
{
    private float[] _samples = new float[initialCapacity];
    private int _stored;

    public long Count { get; private set; }

    public void Append(ReadOnlySpan<float> samples)
    {
        if (samples.IsEmpty) return;

        int offset = retain ? _stored : 0;
        EnsureCapacity(checked(offset + samples.Length));
        samples.CopyTo(_samples.AsSpan(offset));
        Count += samples.Length;
        if (retain) _stored += samples.Length;
    }

    public float[] ToArray() => _samples.AsSpan(0, _stored).ToArray();

    private void EnsureCapacity(int required)
    {
        if (required <= _samples.Length) return;
        int capacity = Math.Max(required, checked(_samples.Length * 2));
        Array.Resize(ref _samples, capacity);
    }
}
