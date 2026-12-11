using Deckle.Autocorrect;
using Xunit;

namespace Deckle.Autocorrect.Tests;

[Trait("Category", "integration")]
public sealed class AutocorrectEngineCorrectionTests
{
    [Theory]
    [InlineData('.')]
    [InlineData('!')]
    [InlineData('?')]
    [InlineData('…')]
    [InlineData(':')]
    [InlineData(';')]
    [InlineData('(')]
    [InlineData(')')]
    [InlineData('"')]
    public void PunctuationIsDecodedAsTypedTextAndCommitsTheVisibleWord(char boundary)
    {
        using var h = new AutocorrectEngineHarness(ScriptedPolicy.Maps("mot", "môt"));
        h.Prober.Surface = AutocorrectEngineHarness.Editable();
        h.Start();

        h.Type($"mot{boundary}");

        Assert.Equal($"môt{boundary}", h.VisibleText);
        Assert.Equal(
            ($"mot{boundary}", $"môt{boundary}"),
            Assert.Single(h.Injector.Calls));
    }

    [Fact]
    public void CommittingAWordOnAnEnrolledSurfaceAppliesThePolicyVerdict()
    {
        using var h = new AutocorrectEngineHarness(ScriptedPolicy.Maps("ca", "ça"));
        h.Prober.Surface = AutocorrectEngineHarness.Editable();
        Assert.True(h.Start());

        h.Type("ca ");

        var call = Assert.Single(h.Injector.Calls);
        Assert.Equal(("ca ", "ça "), call);
        var applied = Assert.Single(h.Applied);
        Assert.Equal("ca", applied.Original);
        Assert.Equal("ça", applied.Replacement);
        Assert.Equal(CorrectionReason.LexicalGate, applied.Reason);
        Assert.Equal("ça ", h.VisibleText);
    }

    [Fact]
    public void TheLiveWordIsNotCorrectedUntilABoundaryCommitsIt()
    {
        using var h = new AutocorrectEngineHarness(ScriptedPolicy.Maps("ca", "ça"));
        h.Prober.Surface = AutocorrectEngineHarness.Editable();
        h.Start();

        h.Type("ca");

        Assert.Empty(h.Injector.Calls);
        Assert.Empty(h.Applied);
    }

    [Fact]
    public void AWordThePolicyLeavesAloneIsNeverInjected()
    {
        using var h = new AutocorrectEngineHarness();
        h.Prober.Surface = AutocorrectEngineHarness.Editable();
        h.Start();

        h.Type("hello ");

        Assert.Empty(h.Injector.Calls);
        Assert.Empty(h.Applied);
    }

    [Fact]
    public void TheLeftContextIsHandedToThePolicy()
    {
        var policy = new ScriptedPolicy((_, _) => null);
        using var h = new AutocorrectEngineHarness(policy);
        h.Prober.Surface = AutocorrectEngineHarness.Editable();
        h.Start();

        h.Type("bonjour ca ");

        Assert.Contains(("bonjour", (string?)null), policy.Calls);
        Assert.Contains(("ca", (string?)"bonjour"), policy.Calls);
    }

    [Fact]
    public void AFailedInjectionRaisesInjectionFailedAndAppliesNothing()
    {
        using var h = new AutocorrectEngineHarness(ScriptedPolicy.Maps("ca", "ça"));
        h.Prober.Surface = AutocorrectEngineHarness.Editable();
        h.Injector.Result = false;
        h.Start();

        h.Type("ca ");

        var fail = Assert.Single(h.InjectionFailures);
        Assert.Equal(("ca", "ça"), fail);
        Assert.Empty(h.Applied);
        Assert.Equal("ca ", h.VisibleText);

        h.Injector.Result = true;
        h.Type("ami ");

        Assert.Contains(("ami", (string?)null), ((ScriptedPolicy)h.Policy).Calls);
    }

    [Fact]
    public void ForeignInjectedTextInvalidatesContextWhileDeckleTaggedInputDoesNot()
    {
        var policy = new ScriptedPolicy((_, _) => null);
        using var h = new AutocorrectEngineHarness(policy);
        h.Prober.Surface = AutocorrectEngineHarness.Editable();
        h.Start();

        h.Type("bonjour ");
        h.RaiseInjected('x');
        h.Type("ami ");
        h.RaiseForeignInjected('x');
        h.Type("salut ");

        Assert.Contains(("ami", (string?)"bonjour"), policy.Calls);
        Assert.Contains(("salut", (string?)null), policy.Calls);
        Assert.Equal("bonjour ami xsalut ", h.VisibleText);
    }

    [Fact]
    public void ForeignUnicodeAutocorrectRealignsTheCommittedWordForFollowingTyping()
    {
        var policy = new ScriptedPolicy((_, _) => null);
        using var h = new AutocorrectEngineHarness(policy);
        h.Prober.Surface = AutocorrectEngineHarness.Editable();
        h.Start();

        h.Type("une qualite");
        h.ForeignReplaceSuffix("qualite", "qualité ");
        h.Type("suivante ");

        Assert.Equal("une qualité suivante ", h.VisibleText);
        Assert.Contains(("suivante", (string?)"qualité"), policy.Calls);
    }

    [Fact]
    public void AnElisionCorrectionDoesNotDoubleTheApostrophe()
    {
        using var h = new AutocorrectEngineHarness(ScriptedPolicy.Maps("j'", "J'"));
        h.Prober.Surface = AutocorrectEngineHarness.Editable();
        h.Start();

        h.Type("j'");

        var call = Assert.Single(h.Injector.Calls);
        Assert.Equal(("j'", "J'"), call);
        Assert.Equal("J'", h.VisibleText);
    }
}
