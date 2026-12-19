using Deckle.Llm;

namespace Deckle.Llm.Rewrite;

public sealed class ParagraphRewriteAvailabilityMonitor
{
    static readonly Lazy<ParagraphRewriteAvailabilityMonitor> _instance =
        new(() => new ParagraphRewriteAvailabilityMonitor(new OllamaParagraphRewriteProbe()));

    public static ParagraphRewriteAvailabilityMonitor Instance => _instance.Value;

    readonly IParagraphRewriteProbe _probe;
    int _state = (int)ParagraphRewriteAvailability.Unknown;
    int _generation;

    public ParagraphRewriteAvailabilityMonitor(IParagraphRewriteProbe probe) => _probe = probe;

    public ParagraphRewriteAvailability Current =>
        (ParagraphRewriteAvailability)Volatile.Read(ref _state);

    public event Action? Changed;

    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        int generation = Interlocked.Increment(ref _generation);

        ParagraphRewriteAvailability result;
        try
        {
            result = await _probe.ProbeAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch
        {
            result = ParagraphRewriteAvailability.OllamaUnreachable;
        }

        if (generation != Volatile.Read(ref _generation)) return;

        var previous = (ParagraphRewriteAvailability)Interlocked.Exchange(ref _state, (int)result);
        if (previous == result) return;

        DeckleLlmSource.Log.ParagraphRewriteAvailabilityChanged(result.Name(), previous.Name());
        Changed?.Invoke();
    }
}
