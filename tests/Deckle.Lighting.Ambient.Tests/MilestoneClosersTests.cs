using Deckle.TestSupport;
using Xunit;

namespace Deckle.Lighting.Ambient.Tests;

[Trait("Category", "observability")]
public sealed class MilestoneClosersTests
{
    [Fact]
    public void DeckleAmbientSourceRecoveryClosersTravelInTheLog()
    {
        IReadOnlyList<string> outside = ProviderManifest.ClosersOutsideTheLog(
            typeof(DeckleAmbientSource), nameof(DeckleAmbientSource.PipelineIncidentAbandoned));

        Assert.Empty(outside);
    }
}
