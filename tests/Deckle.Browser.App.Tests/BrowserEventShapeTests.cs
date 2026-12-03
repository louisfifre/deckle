using System.Diagnostics.Tracing;
using System.Reflection;
using Deckle.Browser.Views;
using Xunit;

namespace Deckle.Browser.App.Tests;

// D10.8, "each log event has its observability test": an EventSource drops an
// event without an error when WriteEvent's arguments do not match the method's
// signature. Each test calls the event's method with neutral sample values and
// asserts that exactly one event with the event's id was written, at the level
// its [Event] attribute declares, with the method's parameter names and the
// values passed.
[Trait("Category", "observability")]
public sealed class BrowserEventShapeTests
{
    private static EventWrittenEventArgs CallAndRead(EventSource source, string method, int id, object[] values, Action call)
    {
        MethodInfo info = source.GetType().GetMethod(method)!;
        EventLevel level = info.GetCustomAttribute<EventAttribute>()!.Level;
        using var listener = new Capture();
        listener.EnableEvents(source, level, EventKeywords.All);

        call();

        EventWrittenEventArgs written = Assert.Single(
            listener.Snapshot(),
            e => e.EventId == id && e.Payload is { } p && p.Count == values.Length && p.Zip(values).All(x => Equals(x.First, x.Second)));
        Assert.Equal(level, written.Level);
        Assert.Equal(info.GetParameters().Select(p => p.Name!).ToArray(), written.PayloadNames!.ToArray());
        for (int i = 0; i < values.Length; i++) Assert.Equal(values[i], written.Payload![i]);
        return written;
    }

    [Fact]
    public void AppStartingIsWrittenWithTheVersionTheBuildTheSessionAndPid() =>
        CallAndRead(DeckleBrowserAppSource.Log, nameof(DeckleBrowserAppSource.AppStarting), DeckleBrowserAppSource.EvtAppStarting,
            ["1.2.3-shape", "build-shape", "session-shape-a", 4101],
            () => DeckleBrowserAppSource.Log.AppStarting("1.2.3-shape", "build-shape", "session-shape-a", 4101));

    [Fact]
    public void AppEndedIsWrittenWithTheSessionThePidTheOutcomeAndTheDuration() =>
        CallAndRead(DeckleBrowserAppSource.Log, nameof(DeckleBrowserAppSource.AppEnded), DeckleBrowserAppSource.EvtAppEnded,
            ["session-shape-b", 4102, "outcome-shape", 1234L],
            () => DeckleBrowserAppSource.Log.AppEnded("session-shape-b", 4102, "outcome-shape", 1234L));

    [Fact]
    public void UnhandledExceptionIsWrittenWithTheOriginTheTypeAndTheMessage() =>
        CallAndRead(DeckleBrowserAppSource.Log, nameof(DeckleBrowserAppSource.UnhandledException), DeckleBrowserAppSource.EvtUnhandledException,
            ["origin-shape", "type-shape", "message-shape"],
            () => DeckleBrowserAppSource.Log.UnhandledException("origin-shape", "type-shape", "message-shape"));

    [Fact]
    public void SurvivedExceptionIsWrittenWithTheOriginTheTypeTheSiteAndTheMessage() =>
        CallAndRead(DeckleBrowserAppSource.Log, nameof(DeckleBrowserAppSource.SurvivedException), DeckleBrowserAppSource.EvtSurvivedException,
            ["origin-shape", "type-shape", "site-shape", "message-shape"],
            () => DeckleBrowserAppSource.Log.SurvivedException("origin-shape", "type-shape", "site-shape", "message-shape"));

    [Fact]
    public void SurvivedExceptionRepeatedIsWrittenWithTheOccurrences() =>
        CallAndRead(DeckleBrowserAppSource.Log, nameof(DeckleBrowserAppSource.SurvivedExceptionRepeated), DeckleBrowserAppSource.EvtSurvivedExceptionRepeated,
            ["origin-shape", "type-shape", "site-shape", 7],
            () => DeckleBrowserAppSource.Log.SurvivedExceptionRepeated("origin-shape", "type-shape", "site-shape", 7));

    [Fact]
    public void SurvivedStackIsWrittenWithTheStackTrace() =>
        CallAndRead(DeckleBrowserAppSource.Log, nameof(DeckleBrowserAppSource.SurvivedStack), DeckleBrowserAppSource.EvtSurvivedStack,
            ["stack-shape-a"],
            () => DeckleBrowserAppSource.Log.SurvivedStack("stack-shape-a"));

    [Fact]
    public void WebViewMeasuredIsWrittenWithTheProcessesAndThePrivateBytes() =>
        CallAndRead(DeckleBrowserAppSource.Log, nameof(DeckleBrowserAppSource.WebViewMeasured), DeckleBrowserAppSource.EvtWebViewMeasured,
            [6L, 123456789L],
            () => DeckleBrowserAppSource.Log.WebViewMeasured(6L, 123456789L));

    [Fact]
    public void WebAppShellFailedIsWrittenWithWhatWasRefusedAndTheExceptionType() =>
        CallAndRead(DeckleBrowserViewsSource.Log, nameof(DeckleBrowserViewsSource.WebAppShellFailed), DeckleBrowserViewsSource.EvtWebAppShellFailed,
            ["window-shape", "type-shape"],
            () => DeckleBrowserViewsSource.Log.WebAppShellFailed("window-shape", "type-shape"));

    [Fact]
    public void SessionSaveFailedIsWrittenWithTheExceptionType() =>
        CallAndRead(DeckleBrowserViewsSource.Log, nameof(DeckleBrowserViewsSource.SessionSaveFailed), DeckleBrowserViewsSource.EvtSessionSaveFailed,
            ["type-shape-save"],
            () => DeckleBrowserViewsSource.Log.SessionSaveFailed("type-shape-save"));

    [Fact]
    public void BlockerOffListFailedIsWrittenWithTheStageAndTheExceptionType() =>
        CallAndRead(DeckleBrowserViewsSource.Log, nameof(DeckleBrowserViewsSource.BlockerOffListFailed), DeckleBrowserViewsSource.EvtBlockerOffListFailed,
            ["stage-shape", "type-shape-blocker"],
            () => DeckleBrowserViewsSource.Log.BlockerOffListFailed("stage-shape", "type-shape-blocker"));

    [Fact]
    public void PageSuspendedIsWrittenWithTheOutcome() =>
        CallAndRead(DeckleBrowserViewsSource.Log, nameof(DeckleBrowserViewsSource.PageSuspended), DeckleBrowserViewsSource.EvtPageSuspended,
            [true],
            () => DeckleBrowserViewsSource.Log.PageSuspended(true));

    [Fact]
    public void WebViewReadyIsWrittenWithTheDuration() =>
        CallAndRead(DeckleBrowserViewsSource.Log, nameof(DeckleBrowserViewsSource.WebViewReady), DeckleBrowserViewsSource.EvtWebViewReady,
            [987654L],
            () => DeckleBrowserViewsSource.Log.WebViewReady(987654L));

    [Fact]
    public void WebViewFailedIsWrittenWithTheExceptionTypeAndMessage() =>
        CallAndRead(DeckleBrowserViewsSource.Log, nameof(DeckleBrowserViewsSource.WebViewFailed), DeckleBrowserViewsSource.EvtWebViewFailed,
            ["type-shape-view", "message-shape-view"],
            () => DeckleBrowserViewsSource.Log.WebViewFailed("type-shape-view", "message-shape-view"));

    [Fact]
    public void EngineVersionIsWrittenWithTheVersion() =>
        CallAndRead(DeckleBrowserViewsSource.Log, nameof(DeckleBrowserViewsSource.EngineVersion), DeckleBrowserViewsSource.EvtEngineVersion,
            ["9.8.7.6-shape"],
            () => DeckleBrowserViewsSource.Log.EngineVersion("9.8.7.6-shape"));

    [Fact]
    public void TrackingPreventionFailedIsWrittenWithTheExceptionType() =>
        CallAndRead(DeckleBrowserViewsSource.Log, nameof(DeckleBrowserViewsSource.TrackingPreventionFailed), DeckleBrowserViewsSource.EvtTrackingPreventionFailed,
            ["type-shape-tracking"],
            () => DeckleBrowserViewsSource.Log.TrackingPreventionFailed("type-shape-tracking"));

    [Fact]
    public void ProcessFailedIsWrittenWithTheProcessKind() =>
        CallAndRead(DeckleBrowserViewsSource.Log, nameof(DeckleBrowserViewsSource.ProcessFailed), DeckleBrowserViewsSource.EvtProcessFailed,
            ["kind-shape"],
            () => DeckleBrowserViewsSource.Log.ProcessFailed("kind-shape"));

    [Fact]
    public void AdblockEngineBuiltIsWrittenWithTheRuleCountAndTheDuration() =>
        CallAndRead(DeckleBrowserViewsSource.Log, nameof(DeckleBrowserViewsSource.AdblockEngineBuilt), DeckleBrowserViewsSource.EvtAdblockEngineBuilt,
            [112233, 445566L],
            () => DeckleBrowserViewsSource.Log.AdblockEngineBuilt(112233, 445566L));

    [Fact]
    public void AdblockBuildFailedIsWrittenWithTheExceptionType() =>
        CallAndRead(DeckleBrowserViewsSource.Log, nameof(DeckleBrowserViewsSource.AdblockBuildFailed), DeckleBrowserViewsSource.EvtAdblockBuildFailed,
            ["type-shape-build"],
            () => DeckleBrowserViewsSource.Log.AdblockBuildFailed("type-shape-build"));

    [Fact]
    public void UboResourcesConvertedIsWrittenWithTheResourceCountAndTheDuration() =>
        CallAndRead(DeckleBrowserViewsSource.Log, nameof(DeckleBrowserViewsSource.UboResourcesConverted), DeckleBrowserViewsSource.EvtUboResourcesConverted,
            [334455, 667788L],
            () => DeckleBrowserViewsSource.Log.UboResourcesConverted(334455, 667788L));

    [Fact]
    public void FullScreenChangedIsWrittenWithTheStateAndWhoAskedForIt() =>
        CallAndRead(DeckleBrowserViewsSource.Log, nameof(DeckleBrowserViewsSource.FullScreenChanged), DeckleBrowserViewsSource.EvtFullScreenChanged,
            [true, false],
            () => DeckleBrowserViewsSource.Log.FullScreenChanged(true, false));

    [Fact]
    public void CosmeticScriptMissedIsWrittenWithoutAPayload() =>
        CallAndRead(DeckleBrowserViewsSource.Log, nameof(DeckleBrowserViewsSource.CosmeticScriptMissed), DeckleBrowserViewsSource.EvtCosmeticScriptMissed,
            [],
            () => DeckleBrowserViewsSource.Log.CosmeticScriptMissed());

    [Fact]
    public void SessionFileSetAsideIsWrittenWithoutAPayload() =>
        CallAndRead(DeckleBrowserViewsSource.Log, nameof(DeckleBrowserViewsSource.SessionFileSetAside), DeckleBrowserViewsSource.EvtSessionFileSetAside,
            [],
            () => DeckleBrowserViewsSource.Log.SessionFileSetAside());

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
