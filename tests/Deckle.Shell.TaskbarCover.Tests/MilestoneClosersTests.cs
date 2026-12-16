using Deckle.TestSupport;
using Xunit;

namespace Deckle.Shell.TaskbarCover.Tests;

[Trait("Category", "observability")]
public sealed class MilestoneClosersTests
{
    [Fact]
    public void DeckleShellTaskbarCoverSourceRecoveryClosersTravelInTheLog()
    {
        IReadOnlyList<string> outside = ProviderManifest.ClosersOutsideTheLog(typeof(DeckleShellTaskbarCoverSource));

        Assert.Empty(outside);
    }
}
