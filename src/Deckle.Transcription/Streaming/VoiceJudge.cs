namespace Deckle.Transcription;

internal sealed class VoiceJudge(Func<ReadOnlySpan<float>, float> probability, IDisposable? owner = null) : IDisposable
{
    public Func<ReadOnlySpan<float>, float> Probability { get; } = probability;

    public void Dispose() => owner?.Dispose();
}
