using Deckle.TestSupport;
using Xunit;

namespace Deckle.Audio.Tests;

[Trait("Category", "observability")]
public sealed class MilestoneClosersTests
{
    [Fact]
    public void DeckleAudioSourceRecoveryClosersTravelInTheLog()
    {
        IReadOnlyList<string> outside = ProviderManifest.ClosersOutsideTheLog(typeof(DeckleAudioSource));

        Assert.Empty(outside);
    }
}
