using Deckle.TestSupport;
using Xunit;

namespace Deckle.Shell.Tests;

[Trait("Category", "observability")]
public sealed class MilestoneClosersTests
{
    [Fact]
    public void DeckleShellSourceRecoveryClosersTravelInTheLog()
    {
        IReadOnlyList<string> outside = ProviderManifest.ClosersOutsideTheLog(typeof(DeckleShellSource), "TrayIconRestored");

        Assert.Empty(outside);
    }
}
