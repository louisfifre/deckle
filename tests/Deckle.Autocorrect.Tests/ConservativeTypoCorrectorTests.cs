using System.Collections.Generic;
using System.IO;
using Deckle.Autocorrect;
using Xunit;

namespace Deckle.Autocorrect.Tests;

public class ConservativeTypoCorrectorTests
{
    private const string FrenchTsv =
        "bonjour\t300\nballet\t100\nbillet\t100\nobscur\t2\nchat\t90\nmonde\t100\n";

    private const string EnglishTsv = "the\t60000\nmode\t0.1\n";

    private static ConservativeTypoCorrector Corrector(
        string? frenchTsv = null,
        FrequencyLexicon? english = null,
        IPersonalLexicon? personal = null)
    {
        var french = FrequencyLexicon.LoadTsv(new StringReader(frenchTsv ?? FrenchTsv));
        return new ConservativeTypoCorrector(french, english, personal);
    }

    [Fact]
    [Trait("Category", "unit")]
    public void CorrectsTransposition()
    {
        var d = Corrector().Evaluate("bonjuor", []);

        Assert.NotNull(d);
        Assert.Equal("bonjour", d!.Replacement);
        Assert.Equal(CorrectionReason.TypoCorrection, d.Reason);
    }

    [Fact]
    [Trait("Category", "unit")]
    public void ComposesATranspositionWithMissingDiacritics()
    {
        FrequencyLexicon french = FrequencyLexicon.LoadTsv(new StringReader(
            "préparer\t300\npréparé\t20\n"));
        var corrector = new ConservativeTypoCorrector(
            french, accentIndex: AccentIndex.Build(french));

        CorrectionDecision? decision = corrector.Evaluate("preaprer", []);

        Assert.NotNull(decision);
        Assert.Equal("préparer", decision!.Replacement);
        Assert.Equal(CorrectionReason.TypoCorrection, decision.Reason);
    }

    [Fact]
    [Trait("Category", "unit")]
    public void CorrectsMissingLetter()
    {
        var d = Corrector().Evaluate("bonjor", []);

        Assert.Equal("bonjour", d!.Replacement);
        Assert.Equal(CorrectionReason.TypoCorrection, d.Reason);
    }

    [Fact]
    [Trait("Category", "unit")]
    public void CorrectsAdjacentSubstitution()
    {
        var d = Corrector().Evaluate("bobjour", []);

        Assert.Equal("bonjour", d!.Replacement);
        Assert.Equal(CorrectionReason.TypoCorrection, d.Reason);
    }

    [Fact]
    [Trait("Category", "unit")]
    public void PreservesSentenceInitialCase()
    {
        var d = Corrector().Evaluate("Bonjuor", []);

        Assert.Equal("Bonjour", d!.Replacement);
    }

    [Fact]
    [Trait("Category", "unit")]
    public void DominantNeighbourWins()
    {
        var d = Corrector("ballet\t2000\nbillet\t100\n").Evaluate("bllet", []);

        Assert.Equal("ballet", d!.Replacement);
        Assert.Equal(CorrectionReason.TypoCorrection, d.Reason);
    }

    [Fact]
    [Trait("Category", "unit")]
    public void ValidFrenchWordIsNeverTouched()
    {
        Assert.Null(Corrector().Evaluate("chat", []));
    }

    [Fact]
    [Trait("Category", "unit")]
    public void NonAdjacentSubstitutionOnAShortWordIsNotAPlausibleSlip()
    {
        Assert.Null(Corrector().Evaluate("zhat", []));
    }

    [Fact]
    [Trait("Category", "unit")]
    public void AmbiguousNeighboursAreLeftAlone()
    {
        Assert.Null(Corrector().Evaluate("bllet", []));
    }

    [Fact]
    [Trait("Category", "unit")]
    public void RareNeighbourBelowFloorIsLeftAlone()
    {
        Assert.Null(Corrector("obscur\t1.5\n").Evaluate("obscru", []));
    }

    [Fact]
    [Trait("Category", "unit")]
    public void ShortWordIsLeftAlone()
    {
        Assert.Null(Corrector().Evaluate("ch", []));
    }

    [Fact]
    [Trait("Category", "unit")]
    public void ProperNounMidSentenceIsLeftAlone()
    {
        Assert.Null(Corrector().Evaluate("Bonjuor", ["salut"]));
    }

    [Fact]
    [Trait("Category", "unit")]
    public void EnglishShapedTokenIsCorrectedWithoutTheGlobalEnglishSeed()
    {
        var d = Corrector().Evaluate("mode", []);

        Assert.NotNull(d);
        Assert.Equal("monde", d!.Replacement);
        Assert.Equal(CorrectionReason.TypoCorrection, d.Reason);
    }

    [Fact]
    [Trait("Category", "unit")]
    public void ValidEnglishWordIsNotFrenchified()
    {
        var english = FrequencyLexicon.LoadTsv(new StringReader(EnglishTsv));
        Assert.Null(Corrector(english: english).Evaluate("mode", []));
    }

    [Fact]
    [Trait("Category", "unit")]
    public void PrimaryLexiconCanComeFromTheFrequencyInterface()
    {
        var french = new StubFrequencyLexicon(new()
        {
            ["bonjour"] = 300,
        });

        var d = new ConservativeTypoCorrector(french).Evaluate("bonjuor", []);

        Assert.NotNull(d);
        Assert.Equal("bonjour", d!.Replacement);
    }

    [Fact]
    [Trait("Category", "unit")]
    public void AdoptedWordShieldsItself()
    {
        var personal = new StubPersonal(adopted: new() { "bonjuor" });
        Assert.Null(Corrector(personal: personal).Evaluate("bonjuor", []));
    }

    [Fact]
    [Trait("Category", "unit")]
    public void DigitBearingTokenIsLeftAlone()
    {
        Assert.Null(Corrector().Evaluate("bonj0ur", []));
    }

    [Fact]
    [Trait("Category", "unit")]
    public void CamelCaseIdentifierIsLeftAlone()
    {
        Assert.Null(Corrector().Evaluate("onKeyDown", []));
    }

    [Fact]
    [Trait("Category", "unit")]
    public void GibberishWithNoNeighbourIsLeftAlone()
    {
        Assert.Null(Corrector().Evaluate("zzzzz", []));
    }

    [Fact]
    [Trait("Category", "unit")]
    public void CorrectsTwoEditFault()
    {
        var d = Corrector().Evaluate("bonjuro", []);

        Assert.Equal("bonjour", d!.Replacement);
        Assert.Equal(CorrectionReason.TypoCorrection, d.Reason);
    }

    [Fact]
    [Trait("Category", "unit")]
    public void TwoEditFaultOnShortWordIsLeftAlone()
    {
        Assert.Null(Corrector().Evaluate("xonde", []));
    }

    [Fact]
    [Trait("Category", "unit")]
    public void RelaxedDominanceResolvesAModerateRatio()
    {
        var d = Corrector("ballet\t600\nbillet\t100\n").Evaluate("bllet", []);

        Assert.Equal("ballet", d!.Replacement);
        Assert.Equal(CorrectionReason.TypoCorrection, d.Reason);
    }

    private sealed class StubPersonal : IPersonalLexicon
    {
        private readonly HashSet<string> _adopted;
        private readonly HashSet<(string, string)> _suppressed;

        public StubPersonal(
            HashSet<string>? adopted = null,
            HashSet<(string original, string replacement)>? suppressed = null)
        {
            _adopted = adopted ?? new();
            _suppressed = suppressed ?? new();
        }

        public bool IsAdopted(string word) => _adopted.Contains(word.ToLowerInvariant());

        public bool IsSuppressed(string original, string replacement) =>
            _suppressed.Contains((original.ToLowerInvariant(), replacement.ToLowerInvariant()));

        public IReadOnlyCollection<string> AdoptedWords => _adopted;
    }

    private sealed class StubFrequencyLexicon(Dictionary<string, double> entries) : IFrequencyLexicon
    {
        public bool Contains(string lowerForm) => entries.ContainsKey(lowerForm);

        public double FrequencyOf(string lowerForm) =>
            entries.TryGetValue(lowerForm, out double frequency) ? frequency : 0.0;
    }
}
