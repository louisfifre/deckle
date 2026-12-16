using Deckle.Transcription.Parakeet.Decoding;
using Deckle.Transcription.Parakeet.Tokenization;

namespace Deckle.Transcription.Parakeet;

internal sealed class ParakeetLoadedModel : IDisposable
{
    private readonly IDisposable[] _owned;

    public ParakeetLoadedModel(
        ParakeetVocabulary vocabulary,
        IParakeetEncoder encoder,
        ITdtJoint joint,
        string accelerator,
        string? gpuFallbackExceptionType = null,
        params IDisposable[] owned)
    {
        Vocabulary = vocabulary;
        Encoder = encoder;
        Joint = joint;
        Accelerator = accelerator;
        GpuFallbackExceptionType = gpuFallbackExceptionType;
        _owned = owned;
    }

    public ParakeetVocabulary Vocabulary { get; }
    public IParakeetEncoder Encoder { get; }
    public ITdtJoint Joint { get; }

    public string Accelerator { get; }

    public string? GpuFallbackExceptionType { get; }

    public void Dispose()
    {
        foreach (IDisposable owned in _owned) owned.Dispose();
    }
}

internal static class ParakeetAccelerators
{
    public const string Cpu = "CPU";
    public const string DirectMl = "DirectML";
}

internal sealed record ParakeetLoadOutcome(
    ParakeetLoadedModel? Model,
    string? ErrorReason,
    string? FailedPath,
    string ExceptionType = "",
    string ExceptionMessage = "")
{
    public static ParakeetLoadOutcome Loaded(ParakeetLoadedModel model) => new(model, null, null);

    public static ParakeetLoadOutcome Failed(string reason, string path, string exceptionType = "", string exceptionMessage = "") =>
        new(null, reason, path, exceptionType, exceptionMessage);
}

internal interface IParakeetModelLoader
{
    ParakeetLoadOutcome Load(ParakeetModelFiles files, ParakeetEncoderPrecision precision, bool useGpu);
}
