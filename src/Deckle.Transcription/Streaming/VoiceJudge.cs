namespace Deckle.Transcription;

// One segmented session's voice judge: the speech probability of one
// 512-sample window at 16 kHz, and what to release when the session ends
// (the session's own SileroVad in production).
internal sealed class VoiceJudge(Func<ReadOnlySpan<float>, float> probability, IDisposable? owner = null) : IDisposable
{
    public Func<ReadOnlySpan<float>, float> Probability { get; } = probability;

    public void Dispose() => owner?.Dispose();
}
