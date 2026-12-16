using Deckle.TestSupport;
using Xunit;

namespace Deckle.Transcription.Tests;

[Trait("Category", "observability")]
public sealed class MilestoneClosersTests
{
    [Fact]
    public void DeckleWhispSourceRecoveryClosersTravelInTheLog()
    {
        IReadOnlyList<string> outside = ProviderManifest.ClosersOutsideTheLog(typeof(DeckleWhispSource));

        Assert.Empty(outside);
    }

    [Fact]
    public void DeckleLlmSourceRecoveryClosersTravelInTheLog()
    {
        IReadOnlyList<string> outside = ProviderManifest.ClosersOutsideTheLog(typeof(Deckle.Llm.DeckleLlmSource));

        Assert.Empty(outside);
    }
}
