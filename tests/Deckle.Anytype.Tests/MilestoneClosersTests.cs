using Deckle.TestSupport;
using Xunit;

namespace Deckle.Anytype.Tests;

[Trait("Category", "observability")]
public sealed class MilestoneClosersTests
{
    [Fact]
    public void DeckleAnytypeSourceRecoveryClosersTravelInTheLog()
    {
        IReadOnlyList<string> outside = ProviderManifest.ClosersOutsideTheLog(typeof(DeckleAnytypeSource), "BackendResponsive", "BackendReconciliationLeaseWaitEnded");

        Assert.Empty(outside);
    }
}
