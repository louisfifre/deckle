using System.Diagnostics.Tracing;
using System.Net;
using Deckle.Browser.Views;
using Xunit;

namespace Deckle.Browser.App.Tests;

// D8.6, "a refresh that fails ... says so in the log": a list or a uBlock Origin
// module that cannot be fetched writes a Warning event that names the step (the
// list's own name, or the stage) and, for the scriptlets, the reason. Each event
// is reached the way the product reaches it: the fetch's failure callback is
// the log's method.
[Trait("Category", "observability")]
public sealed class AdblockRefreshFailedEventTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "deckle-refresh-event-" + Guid.NewGuid().ToString("N"));

    public AdblockRefreshFailedEventTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        try { Directory.Delete(_folder, recursive: true); } catch (IOException) { }
    }

    private sealed class Server(HttpStatusCode code) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(code) { Content = new StringContent("") });
    }

    [Fact]
    public async Task AFilterListThatFailsWritesAWarningThatNamesTheList()
    {
        using var listener = new Capture();
        listener.EnableEvents(DeckleBrowserViewsSource.Log, EventLevel.Warning, EventKeywords.All);
        var source = new FilterLists.Source("Step-List-A", new Uri("https://lists.invalid/a.txt"), "a.txt");
        string path = Path.Combine(_folder, "a.txt");
        File.WriteAllText(path, "||kept.example^\n");
        using var http = new HttpClient(new Server(HttpStatusCode.ServiceUnavailable));

        bool fetched = await FilterDownload.FetchAsync(
            http, source, path, DeckleBrowserViewsSource.Log.AdblockListFailed, TestContext.Current.CancellationToken);

        Assert.False(fetched);
        Assert.Equal("||kept.example^\n", File.ReadAllText(path));
        EventWrittenEventArgs written = Assert.Single(
            listener.Snapshot(), e => e.EventId == DeckleBrowserViewsSource.EvtAdblockListFailed && (string?)e.Payload![0] == "Step-List-A");
        Assert.Equal(EventLevel.Warning, written.Level);
        Assert.Equal(["list_name"], written.PayloadNames);
    }

    [Fact]
    public async Task AUboModuleThatFailsWritesAWarningThatNamesTheStepThroughTheRefresh()
    {
        using var listener = new Capture();
        listener.EnableEvents(DeckleBrowserViewsSource.Log, EventLevel.Warning, EventKeywords.All);
        using var http = new HttpClient(new Server(HttpStatusCode.NotFound));

        // Nothing kept: the pinned release's entry module is fetched and fails.
        UboRefreshOutcome outcome = await UboRelease.RefreshAsync(
            http, _folder, DateTimeOffset.UtcNow, _ => Task.FromResult<string?>("[1,2]"),
            TestContext.Current.CancellationToken, DeckleBrowserViewsSource.Log.AdblockListFailed);

        Assert.Equal(UboRefreshKind.Failed, outcome.Kind);
        EventWrittenEventArgs written = Assert.Single(
            listener.Snapshot(), e => e.EventId == DeckleBrowserViewsSource.EvtAdblockListFailed && (string?)e.Payload![0] == "uBlock scriptlets");
        Assert.Equal(EventLevel.Warning, written.Level);
    }

    [Fact]
    public void TheScriptletsFailureCarriesTheStageAndTheReasonAsAWarning()
    {
        using var listener = new Capture();
        listener.EnableEvents(DeckleBrowserViewsSource.Log, EventLevel.Warning, EventKeywords.All);

        DeckleBrowserViewsSource.Log.UboResourcesFailed("refresh-test-stage", "failed-test-reason");

        EventWrittenEventArgs written = Assert.Single(
            listener.Snapshot(), e => e.EventId == DeckleBrowserViewsSource.EvtUboResourcesFailed && (string?)e.Payload![0] == "refresh-test-stage");
        Assert.Equal(EventLevel.Warning, written.Level);
        Assert.Equal(["stage", "reason"], written.PayloadNames);
        Assert.Equal("failed-test-reason", written.Payload![1]);
        Assert.Contains("\n", written.Message);
    }

    private sealed class Capture : EventListener
    {
        private readonly List<EventWrittenEventArgs> _events = [];

        public EventWrittenEventArgs[] Snapshot()
        {
            lock (_events) return [.. _events];
        }

        protected override void OnEventWritten(EventWrittenEventArgs eventData)
        {
            lock (_events) _events.Add(eventData);
        }
    }
}
