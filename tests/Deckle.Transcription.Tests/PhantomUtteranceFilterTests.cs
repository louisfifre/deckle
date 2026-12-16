using Deckle.Transcription;
using Xunit;

namespace Deckle.Transcription.Tests;

[Trait("Category", "regression")]
public sealed class PhantomUtteranceFilterTests
{
    [Fact]
    public void ABriefBlipDecodedIntoManyDoubtfulTokensIsRejected()
    {
        var phantom = new TranscriptionSegment(
            "x", 0, 60, Confidence: 0.601f, NoSpeechProb: 0f,
            TextTokens: 12, MinTokenProbability: 0.079f);

        PhantomUtteranceFilter.Verdict verdict = PhantomUtteranceFilter.Evaluate([phantom], 0.55);

        Assert.True(verdict.Rejected);
        Assert.Equal("token_rate", verdict.Reason);
        Assert.Equal(12, verdict.TextTokens);
    }

    [Fact]
    public void AShortDecodeTheModelDoubtsIsRejectedAsLowConfidence()
    {
        var segment = new TranscriptionSegment(
            "x", 0, 80, Confidence: PhantomUtteranceFilter.DoubtfulAverageProbability - 0.1f, NoSpeechProb: 0f,
            TextTokens: 4, MinTokenProbability: PhantomUtteranceFilter.DoubtfulMinimumProbability / 2);

        PhantomUtteranceFilter.Verdict verdict = PhantomUtteranceFilter.Evaluate([segment], 0.8);

        Assert.True(verdict.Rejected);
        Assert.Equal("low_confidence", verdict.Reason);
        Assert.True(verdict.TokensPerSecond < PhantomUtteranceFilter.MaxPlausibleTokensPerSecond);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void LowConfidenceNeedsBothBoundsStrictlyCrossed(bool averageAtEdge, bool minimumAtEdge)
    {
        float average = averageAtEdge
            ? PhantomUtteranceFilter.DoubtfulAverageProbability
            : PhantomUtteranceFilter.DoubtfulAverageProbability - 0.1f;
        float minimum = minimumAtEdge
            ? PhantomUtteranceFilter.DoubtfulMinimumProbability
            : PhantomUtteranceFilter.DoubtfulMinimumProbability / 2;
        var segment = new TranscriptionSegment(
            "x", 0, 80, Confidence: average, NoSpeechProb: 0f,
            TextTokens: 4, MinTokenProbability: minimum);

        Assert.False(PhantomUtteranceFilter.Evaluate([segment], 0.8).Rejected);
    }

    [Fact]
    public void SegmentsAreJudgedTogetherWithATokenWeightedAverage()
    {
        var clear = new TranscriptionSegment(
            "x", 0, 40, Confidence: 0.9f, NoSpeechProb: 0f, TextTokens: 6, MinTokenProbability: 0.8f);
        var doubtful = new TranscriptionSegment(
            "y", 40, 80, Confidence: 0.2f, NoSpeechProb: 0f, TextTokens: 1, MinTokenProbability: 0.05f);

        PhantomUtteranceFilter.Verdict verdict = PhantomUtteranceFilter.Evaluate([clear, doubtful], 0.9);

        Assert.False(verdict.Rejected);
        Assert.Equal(7, verdict.TextTokens);
        Assert.Equal((6 * 0.9 + 0.2) / 7, verdict.AverageProbability, precision: 3);
        Assert.Equal(0.05, verdict.MinimumProbability, precision: 3);
    }
    [Fact]
    public void AClearShortAnswerIsKept()
    {
        var oui = new TranscriptionSegment(
            "x", 0, 40, Confidence: 0.92f, NoSpeechProb: 0.01f,
            TextTokens: 2, MinTokenProbability: 0.85f);

        Assert.False(PhantomUtteranceFilter.Evaluate([oui], 0.45).Rejected);
    }

    [Fact]
    public void ADoubtfulMinimumAloneDoesNotRejectAShortAnswer()
    {
        var segment = new TranscriptionSegment(
            "x", 0, 50, Confidence: 0.88f, NoSpeechProb: 0f,
            TextTokens: 3, MinTokenProbability: 0.05f);

        Assert.False(PhantomUtteranceFilter.Evaluate([segment], 0.6).Rejected);
    }

    [Fact]
    public void AnImplausibleTokenRateRejectsEvenAConfidentDecode()
    {
        double audio = 0.5;
        int tokens = (int)(PhantomUtteranceFilter.MaxPlausibleTokensPerSecond * audio) + 3;
        var segment = new TranscriptionSegment(
            "x", 0, 50, Confidence: 0.95f, NoSpeechProb: 0f,
            TextTokens: tokens, MinTokenProbability: 0.6f);

        PhantomUtteranceFilter.Verdict verdict = PhantomUtteranceFilter.Evaluate([segment], audio);

        Assert.True(verdict.Rejected);
        Assert.Equal("token_rate", verdict.Reason);
    }

    [Fact]
    public void ALongUtteranceIsNeverRejected()
    {
        var segment = new TranscriptionSegment(
            "x", 0, 300, Confidence: 0.5f, NoSpeechProb: 0f,
            TextTokens: 40, MinTokenProbability: 0.01f);

        Assert.False(PhantomUtteranceFilter.Evaluate(
            [segment], PhantomUtteranceFilter.MaxPhantomAudioSeconds + 0.5).Rejected);
    }

    [Fact]
    public void AResultWithoutTokenCountsIsKept()
    {
        var segment = new TranscriptionSegment("x", 0, 30, 0.1f, 0f);

        Assert.False(PhantomUtteranceFilter.Evaluate([segment], 0.3).Rejected);
    }
}
