using System.Diagnostics.Tracing;
using Deckle.Diagnostics;
using Xunit;

namespace Deckle.App.Tests;

[Trait("Category", "regression")]
public sealed class HudFeedbackSinkTests
{
    [Fact]
    public void A_failing_hud_receiver_is_handed_to_the_dispatcher()
    {
        var sink = new HudFeedbackSink(new ThrowingHud());

        Assert.Throws<InvalidOperationException>(() => sink.Write(Entry("feedback")));
    }

    private static EventEntry Entry(string message)
        => new(
            DateTimeOffset.UtcNow,
            "Deckle-Tests",
            HudFeedbackSink.CanonicalEventName,
            EventLevel.Informational,
            EventKeywords.None,
            ObservationKind.Operational,
            message,
            new Dictionary<string, object?>());

    private sealed class ThrowingHud : IHudFeedbackSink
    {
        public void Write(FeedbackEntry entry) => throw new InvalidOperationException("hud down");
    }
}
