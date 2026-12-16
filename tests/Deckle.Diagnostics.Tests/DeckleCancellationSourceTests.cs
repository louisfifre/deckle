using System.Diagnostics.Tracing;
using Deckle.Diagnostics;
using Deckle.TestSupport;
using Xunit;

namespace Deckle.Diagnostics.Tests;

[Trait("Category", "observability")]
public class DeckleCancellationSourceTests
{
    [Fact]
    public void OperationCancelledIsAMilestoneInformationalOnLifecycleKeyword()
    {
        using var listener = new TestEventListener("Deckle-Cancellation");

        DeckleCancellationSource.Log.OperationCancelled(
            operation: "whisp-transcribe", reason: "user", age_ms: 1500);

        var ev = Assert.Single(listener.Events);
        Assert.Equal(DeckleCancellationSource.EvtOperationCancelled, ev.EventId);
        Assert.Equal(EventLevel.Informational, ev.Level);
        Assert.Equal(ObservationTags.Milestone, ev.Tags & ObservationTags.Milestone);
        Assert.True(ev.HasKeyword(Keywords.Lifecycle));
        Assert.Equal("whisp-transcribe", ev.Payload?[0]);
        Assert.Equal("user", ev.Payload?[1]);
        Assert.Equal(1500, ev.Payload?[2]);
    }

    [Fact]
    public void OperationCancelledAcceptsUnknownAgeSentinel()
    {
        using var listener = new TestEventListener("Deckle-Cancellation");

        DeckleCancellationSource.Log.OperationCancelled(
            operation: "llm-warmup", reason: "shutdown", age_ms: -1);

        var ev = Assert.Single(listener.Events);
        Assert.Equal(-1, ev.Payload?[2]);
    }
}
