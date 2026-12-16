using Deckle.TestSupport;
using Xunit;

namespace Deckle.Autocorrect.Tests;

[Trait("Category", "observability")]
public sealed class MilestoneClosersTests
{
    [Fact]
    public void DeckleAutocorrectSourceRecoveryClosersTravelInTheLog()
    {
        IReadOnlyList<string> outside = ProviderManifest.ClosersOutsideTheLog(typeof(DeckleAutocorrectSource));

        Assert.Empty(outside);
    }
}
