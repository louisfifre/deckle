using System.Collections.Generic;
using System.Linq;
using Deckle.Autocorrect;
using Deckle.Autocorrect.Lab;
using Xunit;

namespace Deckle.Autocorrect.Tests;

[Trait("Category", "unit")]
public class MistouchMinerTests
{
    private sealed class SetLexicon : IFrequencyLexicon
    {
        private readonly HashSet<string> _words;
        public SetLexicon(params string[] words) => _words = new HashSet<string>(words);
        public bool Contains(string lowerForm) => _words.Contains(lowerForm);
        public double FrequencyOf(string lowerForm) => _words.Contains(lowerForm) ? 1 : 0;
    }

    private static readonly IFrequencyLexicon French = new SetLexicon(
        "il", "fait", "beau", "chien", "chat", "bonjour", "monde", "de", "la");

    private static CorpusEntry Entry(
        string final, string history = "", string typed = "", string day = "2026-07-14")
        => new(new SentenceRecord(
            typed.Length > 0 ? typed : final, final, history), true, "test.exe", day);

    private static MistouchMiner.MiningResult Mine(params CorpusEntry[] entries)
        => MistouchMiner.Mine(entries, French, english: null);

    [Theory]
    [InlineData("chuen", "chien", "sub u→i", "substitution")]
    [InlineData("chein", "chien", "transposed ei", "transposition")]
    [InlineData("chhien", "chien", "doubled h", "doubling")]
    [InlineData("chien", "chiens", "dropped s after n", "omission")]
    public void ClassifiesSingleMechanicalEdits(string from, string to, string signature, string kind)
    {
        var classified = MistouchMiner.ClassifySingleEdit(from, to);
        Assert.NotNull(classified);
        Assert.Equal(signature, classified.Value.Signature);
        Assert.Equal(kind, classified.Value.Kind);
    }

    [Theory]
    [InlineData("ecole", "école")]
    [InlineData("chien", "cheval")]
    [InlineData("mot", "mot")]
    public void RefusesWhatIsNotOneMechanicalEdit(string from, string to)
    {
        Assert.Null(MistouchMiner.ClassifySingleEdit(from, to));
    }

    [Fact]
    public void MinesUserRepairsFromTheHistory()
    {
        var result = Mine(Entry("il fait beau.", history: "#1=fqit»user:fait"));

        var family = Assert.Single(result.Families, f => f.Signature == "sub q→a");
        Assert.Equal(1, family.RepairedCount);
        Assert.True(family.Examples[0].Repaired);
    }

    [Fact]
    public void ReadsTheFormBeforeEachUserTransitionNotTheFirstTyped()
    {
        var result = Mine(Entry("il fait beau.", history: "#1=fqit»commit:fait»user:faim"));

        Assert.DoesNotContain(result.Families, f => f.Signature == "sub q→a");
        Assert.Contains(result.Families, f => f.Signature == "sub t→m");
    }

    [Fact]
    public void KeepsUnreadableRepairsVisibleAsUnclassified()
    {
        var result = Mine(Entry("la chat.", history: "#1=bonjour»user:chat"));

        var pair = Assert.Single(result.Unclassified);
        Assert.Equal(("bonjour", "chat"), (pair.From, pair.To));
    }

    [Fact]
    public void MinesUnfixedNonWordsTheAdjacencyRepairReads()
    {
        var result = Mine(Entry("le chuen dort."));

        var family = Assert.Single(result.Families, f => f.Signature == "sub u→i");
        Assert.Equal(1, family.ResidueCount);
        Assert.Equal(0, family.AmbiguousCount);
    }

    [Fact]
    public void FlagsResidueSeveralHypothesesCanRepair()
    {
        var result = MistouchMiner.Mine(
            new[] { Entry("il eort bien.") }, new SetLexicon("dort", "fort", "il", "bien"),
            english: null);

        var toDort = Assert.Single(result.Families, f => f.Signature == "sub e→d");
        var toFort = Assert.Single(result.Families, f => f.Signature == "sub e→f");
        Assert.Equal(1, toDort.AmbiguousCount);
        Assert.Equal(1, toFort.AmbiguousCount);
    }

    [Fact]
    public void MinesTheSemicolonForApostropheAtTheBoundary()
    {
        var result = Mine(Entry("qu;il fait beau."));

        var family = Assert.Single(result.Families, f => f.Signature == "sub ;→'");
        Assert.Equal("qu;il", family.Examples[0].From);
        Assert.Equal("qu'il", family.Examples[0].To);
    }

    [Fact]
    public void MinesTheDroppedSpaceOnlyBetweenTwoWords()
    {
        var result = Mine(
            Entry("il fait,beau dehors."),
            Entry("voir app.jsonl ici."));

        var family = Assert.Single(result.Families, f => f.Signature == "dropped space after ,");
        Assert.Equal(1, family.Evidence);
        Assert.DoesNotContain(result.Families, f => f.Signature == "dropped space after .");
    }

    [Fact]
    public void ResidueSkipsValidWordsAndNonAsciiTokens()
    {
        var result = Mine(Entry("le chat fenêtre."));

        Assert.Empty(result.Families);
    }

    [Fact]
    public void AggregatesEvidenceBySignatureAcrossLanesAndDays()
    {
        var result = Mine(
            Entry("il fait beau.", history: "#1=fqit»user:fait", day: "2026-07-13"),
            Entry("le chqt dort.", day: "2026-07-14"));

        var family = Assert.Single(result.Families, f => f.Signature == "sub q→a");
        Assert.Equal(2, family.Evidence);
        Assert.Equal(1, family.RepairedCount);
        Assert.Equal(1, family.ResidueCount);
        Assert.Equal(2, family.DistinctDays);
        Assert.Equal(0, family.FromWordCount);
    }
}
