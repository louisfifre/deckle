using Xunit;

namespace Deckle.Browser.Tests;

[Trait("Category", "unit")]
public sealed class ExternalLaunchRuleTests
{
    [Fact]
    public void ALaunchTheEngineReportsAsNotUserInitiatedIsCancelled()
    {
        Assert.Equal(ExternalLaunchAnswer.Cancel, ExternalLaunchRule.Decide(false, false));
    }

    [Fact]
    public void AnAlwaysAllowedSiteDoesNotOpenALaunchTheEngineReportsAsNotUserInitiated()
    {
        Assert.Equal(ExternalLaunchAnswer.Cancel, ExternalLaunchRule.Decide(false, true));
    }

    [Fact]
    public void AUserInitiatedLaunchOfAnAlwaysAllowedSiteIsLaunched()
    {
        Assert.Equal(ExternalLaunchAnswer.Launch, ExternalLaunchRule.Decide(true, true));
    }

    [Fact]
    public void AUserInitiatedLaunchOfASiteNotAllowedYetIsAsked()
    {
        Assert.Equal(ExternalLaunchAnswer.Ask, ExternalLaunchRule.Decide(true, false));
    }
}
