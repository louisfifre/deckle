using Deckle.TestSupport;
using Xunit;

namespace Deckle.Settings.Tests;

[Trait("Category", "observability")]
public sealed class MilestoneClosersTests
{
    [Fact]
    public void DeckleSettingsSourceRecoveryClosersTravelInTheLog()
    {
        IReadOnlyList<string> outside = ProviderManifest.ClosersOutsideTheLog(typeof(DeckleSettingsSource));

        Assert.Empty(outside);
    }
}
