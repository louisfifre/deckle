using Deckle.TestSupport;
using Xunit;

namespace Deckle.Vision.Tests;

[Trait("Category", "observability")]
public sealed class MilestoneClosersTests
{
    [Fact]
    public void DeckleVisionSourceRecoveryClosersTravelInTheLog()
    {
        IReadOnlyList<string> outside = ProviderManifest.ClosersOutsideTheLog(
            typeof(DeckleVisionSource),
            nameof(DeckleVisionSource.CaptureIncidentAbandoned));

        Assert.Empty(outside);
    }
}
