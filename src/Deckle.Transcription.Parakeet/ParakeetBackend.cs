namespace Deckle.Transcription.Parakeet;

public sealed partial class ParakeetBackend : IAsrBackend
{
    public string Name => "parakeet";

    private readonly ITranscriptionEngineHost _host;
    private readonly IParakeetModelLoader _loader;

    private readonly object _modelLock = new();

    private readonly object _transcribeLock = new();

    private volatile ParakeetLoadedModel? _model;
    private bool _disposed;

    private bool _loadFailureOpen;

    private bool _gpuFallbackOpen;

    public bool IsModelLoaded => _model is not null;
    public string? DetectedAccelerator => _model?.Accelerator;

    public ParakeetBackend(ITranscriptionEngineHost host)
        : this(host, new OnnxParakeetModelLoader())
    {
    }

    internal ParakeetBackend(ITranscriptionEngineHost host, IParakeetModelLoader loader)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(loader);
        _host = host;
        _loader = loader;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        UnloadModel();
    }
}
