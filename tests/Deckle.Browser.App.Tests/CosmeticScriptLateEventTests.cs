using System.Diagnostics.Tracing;
using Deckle.Browser.Views;
using Xunit;

namespace Deckle.Browser.App.Tests;

// The Warning that says a page loaded without its cosmetic filters: its name,
// its level and its one payload, a count of milliseconds.
[Trait("Category", "observability")]
public sealed class CosmeticScriptLateEventTests
{
    [Fact]
    public void TheLateScriptWarningCarriesTheWaitInMillisecondsOnly()
    {
        using var listener = new Capture();
        listener.EnableEvents(DeckleBrowserViewsSource.Log, EventLevel.Warning, EventKeywords.All);

        DeckleBrowserViewsSource.Log.CosmeticScriptLate(500);

        EventWrittenEventArgs written = Assert.Single(
            listener.Events, e => e.EventId == DeckleBrowserViewsSource.EvtCosmeticScriptLate);
        Assert.Equal("CosmeticScriptLate", written.EventName);
        Assert.Equal(EventLevel.Warning, written.Level);
        Assert.Equal(["wait_ms"], written.PayloadNames);
        Assert.Equal(500L, written.Payload![0]);
        Assert.Contains("\n", written.Message);
        Assert.EndsWith("wait_ms={0}", written.Message);
    }

    private sealed class Capture : EventListener
    {
        public List<EventWrittenEventArgs> Events { get; } = [];

        protected override void OnEventWritten(EventWrittenEventArgs eventData)
        {
            lock (Events) Events.Add(eventData);
        }
    }
}
