using Deckle.TestSupport;
using Xunit;

namespace Deckle.Hud.Tests;

[Trait("Category", "observability")]
public sealed class MilestoneClosersTests
{
    [Fact]
    public void DeckleHudSourceRecoveryClosersTravelInTheLog()
    {
        IReadOnlyList<string> outside = ProviderManifest.ClosersOutsideTheLog(typeof(DeckleHudSource));

        Assert.Empty(outside);
    }
}
