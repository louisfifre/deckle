using Deckle.Transcription;

namespace Deckle.Transcription.Tests;

// Stands in for Silero in the engine tests: a window holding any sound is
// voice, a window of digital silence is not.
internal static class TestVoiceJudges
{
    internal static VoiceJudge? AnySound() => new(window =>
    {
        foreach (float sample in window)
            if (sample != 0f) return 1f;
        return 0f;
    });
}
