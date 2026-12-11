using Deckle.Transcription;

namespace Deckle.App;

internal static class QuitSequence
{
    public static void Run(Func<DrainResult> finishInFlightWork, Action<Exception> drainFailed, Action exit)
    {
        try { finishInFlightWork(); }
        catch (Exception ex) { drainFailed(ex); }

        exit();
    }
}
