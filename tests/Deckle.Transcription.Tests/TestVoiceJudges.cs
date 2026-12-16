using Deckle.Transcription;

namespace Deckle.Transcription.Tests;

internal static class TestVoiceJudges
{
    internal static VoiceJudge? AnySound() => new(window =>
    {
        foreach (float sample in window)
            if (sample != 0f) return 1f;
        return 0f;
    });
}
