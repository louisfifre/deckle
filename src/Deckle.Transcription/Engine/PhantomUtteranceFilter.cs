namespace Deckle.Transcription;

internal static class PhantomUtteranceFilter
{
    internal const double MaxPhantomAudioSeconds = 1.0;

    internal const double MaxPlausibleTokensPerSecond = 12.0;

    internal const float DoubtfulAverageProbability = 0.7f;
    internal const float DoubtfulMinimumProbability = 0.1f;

    internal readonly record struct Verdict(
        bool Rejected,
        string Reason,
        int TextTokens,
        double TokensPerSecond,
        double AverageProbability,
        double MinimumProbability);

    internal static Verdict Evaluate(IReadOnlyList<TranscriptionSegment> segments, double audioSeconds)
    {
        int tokens = 0;
        double weightedP = 0;
        float minP = 1f;
        for (int i = 0; i < segments.Count; i++)
        {
            TranscriptionSegment s = segments[i];
            tokens += s.TextTokens;
            weightedP += (double)s.Confidence * s.TextTokens;
            if (s.TextTokens > 0 && s.MinTokenProbability < minP) minP = s.MinTokenProbability;
        }

        if (tokens == 0 || audioSeconds <= 0)
            return new Verdict(false, "", tokens, 0, 0, 0);

        double avgP = weightedP / tokens;
        double rate = tokens / audioSeconds;

        if (audioSeconds >= MaxPhantomAudioSeconds)
            return new Verdict(false, "", tokens, rate, avgP, minP);

        if (rate > MaxPlausibleTokensPerSecond)
            return new Verdict(true, "token_rate", tokens, rate, avgP, minP);
        if (avgP < DoubtfulAverageProbability && minP < DoubtfulMinimumProbability)
            return new Verdict(true, "low_confidence", tokens, rate, avgP, minP);

        return new Verdict(false, "", tokens, rate, avgP, minP);
    }
}
