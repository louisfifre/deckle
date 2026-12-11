using System.Diagnostics.Tracing;
using Deckle.Diagnostics;
using Deckle.Hud;
using Deckle.TestSupport;
using Xunit;

namespace Deckle.Hud.Tests;

[Collection(HudObservabilityCollection.Name)]
[Trait("Category", "observability")]
public sealed class OverlayCardCloseObservabilityTests
{
    [Fact]
    [Trait("Category", "regression")]
    public void AnOverlayCardThatCannotBeClosedIsAWarningInTheLogWithItsCause()
    {
        OperationalLogAdmission.Configure(static _ => false);
        using var listener = new TestEventListener("Deckle-Hud");

        DeckleHudSource.Log.CleanupFailed("overlay-expiry", nameof(InvalidOperationException), "already closed");

        var ev = Assert.Single(listener.Events, e => e.EventId == DeckleHudSource.EvtCleanupFailed);
        Assert.Equal(EventLevel.Warning, ev.Level);
        Assert.Equal("overlay-expiry", ev.Payload?[0]);
        Assert.Equal(nameof(InvalidOperationException), ev.Payload?[1]);
    }
}