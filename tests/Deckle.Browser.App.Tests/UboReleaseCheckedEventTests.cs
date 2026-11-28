using System.Diagnostics.Tracing;
using Deckle.Browser.Views;
using Xunit;

namespace Deckle.Browser.App.Tests;

// The Informational line that says which release of uBlock Origin's scriptlets is
// in force and what the check came to: two fixed-shape strings, no address.
[Trait("Category", "observability")]
public sealed class UboReleaseCheckedEventTests
{
    [Fact]
    public void TheCheckCarriesTheTagAndTheOutcomeOnly()
    {
        using var listener = new Capture();
        listener.EnableEvents(DeckleBrowserViewsSource.Log, EventLevel.Informational, EventKeywords.All);

        DeckleBrowserViewsSource.Log.UboReleaseChecked("1.78.0", "refreshed");

        EventWrittenEventArgs written = Assert.Single(
            listener.Events, e => e.EventId == DeckleBrowserViewsSource.EvtUboReleaseChecked);
        Assert.Equal("UboReleaseChecked", written.EventName);
        Assert.Equal(EventLevel.Informational, written.Level);
        Assert.Equal(["tag", "outcome"], written.PayloadNames);
        Assert.Equal("1.78.0", written.Payload![0]);
        Assert.Equal("refreshed", written.Payload![1]);
        Assert.Contains("\n", written.Message);
        Assert.EndsWith("outcome={1}", written.Message);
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
