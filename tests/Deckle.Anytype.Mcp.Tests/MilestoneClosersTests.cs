using Deckle.TestSupport;
using Xunit;

namespace Deckle.Anytype.Mcp.Tests;

[Trait("Category", "observability")]
public sealed class MilestoneClosersTests
{
    [Fact]
    public void DeckleAnytypeMcpSourceRecoveryClosersTravelInTheLog()
    {
        IReadOnlyList<string> outside = ProviderManifest.ClosersOutsideTheLog(typeof(DeckleAnytypeMcpSource), "RequestRejectionsEnded");

        Assert.Empty(outside);
    }
}
