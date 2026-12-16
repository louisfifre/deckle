using Deckle.TestSupport;
using Xunit;

namespace Deckle.Orchestration.Tests;

[Trait("Category", "observability")]
public sealed class MilestoneClosersTests
{
    [Fact]
    public void DeckleOrchestrationSourceRecoveryClosersTravelInTheLog()
    {
        IReadOnlyList<string> outside = ProviderManifest.ClosersOutsideTheLog(typeof(DeckleOrchestrationSource));

        Assert.Empty(outside);
    }
}
