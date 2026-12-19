using Deckle.TestSupport;
using Xunit;

namespace Deckle.Shell.Foreground.Tests;

[Trait("Category", "observability")]
public sealed class MilestoneClosersTests
{
    [Fact]
    public void DeckleShellForegroundSourceRecoveryClosersTravelInTheLog()
    {
        IReadOnlyList<string> outside = ProviderManifest.ClosersOutsideTheLog(typeof(DeckleShellForegroundSource));

        Assert.Empty(outside);
    }
}
