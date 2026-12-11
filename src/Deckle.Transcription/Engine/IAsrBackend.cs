using System;
using System.Threading;
using System.Threading.Tasks;

namespace Deckle.Transcription;

public interface IAsrBackend : IDisposable
{
    string Name { get; }

    bool IsModelLoaded { get; }

    string? DetectedAccelerator { get; }

    Task<ModelLoadResult> LoadModelAsync(CancellationToken ct);

    void UnloadModel();

    Task<TranscriptionResult> TranscribeAsync(
        ReadOnlyMemory<float> pcmSamples,
        Action<TranscriptionSegment>? segmentSink,
        CancellationToken ct,
        TranscriptionContext? context = null);
}

public sealed record TranscriptionContext(
    string? PrimingText,
    bool EmitPreamble = true,
    double TimelineOffsetSec = 0,
    bool ContinuesPreviousCall = false);

public sealed record ModelLoadResult(
    bool Success,
    long LoadDurationMs,
    string? Accelerator,
    string? ErrorReason,
    string? ModelPath = null,
    bool GpuRequested = false);

public sealed record TranscriptionResult(
    IReadOnlyList<TranscriptionSegment> Segments,
    string FullText,
    long TotalDurationMs,
    long InitDurationMs,
    bool Aborted,
    int ResultCode,
    string? ErrorReason = null);

public readonly record struct TranscriptionSegment(
    string Text,
    long T0Cs,
    long T1Cs,
    float Confidence,
    float NoSpeechProb,
    int TextTokens = 0,
    float MinTokenProbability = 1f);
