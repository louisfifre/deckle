using Deckle.TestSupport;
using Xunit;

namespace Deckle.App.Tests;

[Trait("Category", "observability")]
public sealed class MilestoneClosersTests
{
    [Fact]
    public void DeckleAppSourceRecoveryClosersTravelInTheLog()
    {
        IReadOnlyList<string> outside = ProviderManifest.ClosersOutsideTheLog(typeof(DeckleAppSource));

        Assert.Empty(outside);
    }
}
