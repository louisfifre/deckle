using System.Collections.Generic;
using System.Linq;
using Deckle.Autocorrect;
using Xunit;

namespace Deckle.Autocorrect.Tests;

[Trait("Category", "unit")]
public class AutocorrectEngineMistouchTests
{
    private static readonly IReadOnlyList<MistouchFamilyRecord> Families = new[]
    {
        new MistouchFamilyRecord("sub ;→'", MistouchFamilyKinds.BoundaryApostrophe),
        new MistouchFamilyRecord("dropped space after ,", MistouchFamilyKinds.BoundaryMissingSpace, ","),
    };

    private static AutocorrectEngineHarness NewHarness() =>
        new(french: new StubFrequencyLexicon(new()
            {
                ["il"] = 1000, ["fait"] = 1000, ["beau"] = 1000,
            }),
            mistouchFamilies: Families);

    [Fact]
    public void RepairsTheApostropheSlipOnTheScreen()
    {
        using var h = NewHarness();
        h.Prober.Surface = AutocorrectEngineHarness.Editable();
        Assert.True(h.Start());

        h.Type("qu;il ");

        var call = Assert.Single(h.Injector.Calls);
        Assert.Equal(("qu;il ", "qu'il "), call);
        var applied = Assert.Single(h.Applied);
        Assert.Equal(CorrectionReason.MistouchFamily, applied.Reason);
    }

    [Fact]
    public void RepairsTheGluedCommaOnTheScreen()
    {
        using var h = NewHarness();
        h.Prober.Surface = AutocorrectEngineHarness.Editable();
        Assert.True(h.Start());

        h.Type("fait,beau ");

        var call = Assert.Single(h.Injector.Calls);
        Assert.Equal(("fait,beau ", "fait, beau "), call);
    }

    [Fact]
    public void LeavesTheSpacedCommaAlone()
    {
        using var h = NewHarness();
        h.Prober.Surface = AutocorrectEngineHarness.Editable();
        Assert.True(h.Start());

        h.Type("fait, beau ");

        Assert.Empty(h.Injector.Calls);
    }

    [Fact]
    public void WithholdsTheRepairWhereCorrectionIsNotArmed()
    {
        using var h = NewHarness();
        h.Prober.Surface = AutocorrectEngineHarness.Editable(process: "stranger");
        Assert.True(h.Start());

        h.Type("qu;il ");

        Assert.Empty(h.Injector.Calls);
    }

    [Fact]
    public void ABackspaceIntoTheRunDisarmsTheRepair()
    {
        using var h = NewHarness();
        h.Prober.Surface = AutocorrectEngineHarness.Editable();
        Assert.True(h.Start());

        h.Type("fait, ");
        h.Backspace();
        h.Type("beau ");

        Assert.Empty(h.Injector.Calls);
    }

    [Fact]
    public void ARetypedRunIsFaithfulAgainAndRepairs()
    {
        using var h = NewHarness();
        h.Prober.Surface = AutocorrectEngineHarness.Editable();
        Assert.True(h.Start());

        h.Type("qu;");
        h.Backspace();
        h.Type(";il ");

        var call = Assert.Single(h.Injector.Calls);
        Assert.Equal(("qu;il ", "qu'il "), call);
    }

    [Fact]
    [Trait("Category", "regression")]
    public void ADeclaredWordCountsAsAWordForTheRepair()
    {
        using var h = new AutocorrectEngineHarness(
            french: new StubFrequencyLexicon(new() { ["fait"] = 1000 }),
            mistouchFamilies: Families,
            adopted: new PersonalLexiconWithTerms(new NoAdoptedWords(), () => ["Deckle"]));
        h.Prober.Surface = AutocorrectEngineHarness.Editable();
        Assert.True(h.Start());

        h.Type("fait,Deckle ");

        var call = Assert.Single(h.Injector.Calls);
        Assert.Equal(("fait,Deckle ", "fait, Deckle "), call);
    }

    private sealed class NoAdoptedWords : IPersonalLexicon
    {
        public bool IsAdopted(string word) => false;
        public bool IsSuppressed(string original, string replacement) => false;
        public IReadOnlyCollection<string> AdoptedWords => [];
    }

    private sealed class StubFrequencyLexicon(Dictionary<string, double> entries) : IFrequencyLexicon
    {
        public bool Contains(string lowerForm) => entries.ContainsKey(lowerForm);
        public double FrequencyOf(string lowerForm) => entries.GetValueOrDefault(lowerForm);
    }
}
