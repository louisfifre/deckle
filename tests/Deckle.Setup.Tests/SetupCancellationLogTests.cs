using System.Diagnostics.Tracing;
using Deckle.Diagnostics;
using Deckle.TestSupport;
using Xunit;

namespace Deckle.Setup.Tests;

[Trait("Category", "observability")]
public sealed class SetupCancellationLogTests
{
    [Fact]
    public void ACancelledItemDownloadIsInformationalAndAMilestone()
    {
        using var listener = new TestEventListener("Deckle-Setup");

        DeckleSetupSource.Log.ItemCancelled();

        var ev = Assert.Single(listener.Events, e => e.EventId == DeckleSetupSource.EvtItemCancelled);
        Assert.Equal(EventLevel.Informational, ev.Level);
        Assert.Equal(ObservationTags.Milestone, ev.Tags & ObservationTags.Milestone);
    }
}