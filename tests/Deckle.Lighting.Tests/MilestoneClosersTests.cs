using Deckle.TestSupport;
using Xunit;

namespace Deckle.Lighting.Tests;

[Trait("Category", "observability")]
public sealed class MilestoneClosersTests
{
    [Fact]
    public void DeckleLightingSourceRecoveryClosersTravelInTheLog()
    {
        IReadOnlyList<string> outside = ProviderManifest.ClosersOutsideTheLog(
            typeof(DeckleLightingSource));

        Assert.Empty(outside);
    }
}
