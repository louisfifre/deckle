namespace Deckle.Transcription;

public sealed partial class TranscriptionEngine
{
    public Task<string?> TranscribeFileToTextAsync(
        string audioFilePath, Action<TranscribedUtterance>? onUtterance = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(audioFilePath);
        if (_disposed) return Task.FromResult<string?>(null);

        var returnText = new FileTextReturn(onUtterance);
        if (_fileTranscriptionQueue.Enqueue([audioFilePath], returnText) == 0)
            return Task.FromResult<string?>(null);

        TryConsumeNextFileTranscription();
        return returnText.Text;
    }
}

internal sealed class FileTextReturn(Action<TranscribedUtterance>? onUtterance)
{
    private readonly TaskCompletionSource<string?> _done =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Action<TranscribedUtterance>? OnUtterance { get; } = onUtterance;

    public Task<string?> Text => _done.Task;

    public void Deliver(string text) => _done.TrySetResult(text);

    public void Settle() => _done.TrySetResult(null);
}
