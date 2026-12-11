using Deckle.Diagnostics;

namespace Deckle.Diagnostics.Logging;

public static class TranscriptionActivityGate
{
    public static bool IsActive
        => OperationalLogAdmission.IsActive(OperationalLogActivity.Transcription);

    public static void SetActive(bool active)
        => OperationalLogAdmission.SetActive(OperationalLogActivity.Transcription, active);
}

public readonly struct TranscriptionActivityScope : System.IDisposable
{
    public static TranscriptionActivityScope Open()
    {
        TranscriptionActivityGate.SetActive(true);
        return default;
    }

    public void Dispose() => TranscriptionActivityGate.SetActive(false);
}
