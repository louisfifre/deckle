using System.Diagnostics.Tracing;
using Deckle.Diagnostics;
using Deckle.Hud;
using Deckle.TestSupport;
using Xunit;

namespace Deckle.Hud.Tests;

// The admission reader is process-wide static state: the collection keeps
// these tests from racing on it.
[Collection(HudObservabilityCollection.Name)]
[Trait("Category", "observability")]
public sealed class DeckleHudSourceTests : IDisposable
{
    public DeckleHudSourceTests()
    {
        OperationalLogAdmission.Configure(
            static activity => activity == OperationalLogActivity.Windowing);
    }

    public void Dispose()
    {
        OperationalLogAdmission.Configure(static _ => false);
    }

    [Fact]
    public void ProximityRollupEmitsVerboseOnHeartbeatKeyword()
    {
        using var listener = new TestEventListener("Deckle-Hud");

        DeckleHudSource.Log.ProximityRollup(
            duration_ms: 4200, samples: 525,
            min_alpha: 100, max_alpha: 240,
            p50_cursor_dist_dip: 64, p95_cursor_dist_dip: 12);

        var ev = Assert.Single(listener.Events);
        Assert.Equal(DeckleHudSource.EvtProximityRollup, ev.EventId);
        Assert.Equal(EventLevel.Verbose, ev.Level);
        Assert.True(ev.HasKeyword(Keywords.Heartbeat));
        Assert.Equal(4200, ev.Payload?[0]);
        Assert.Equal(525, ev.Payload?[1]);
        Assert.Equal((byte)100, ev.Payload?[2]);
        Assert.Equal((byte)240, ev.Payload?[3]);
        Assert.Equal(64, ev.Payload?[4]);
        Assert.Equal(12, ev.Payload?[5]);
    }

    [Fact]
    public void TranscriptPanelVisibilityEmitsVerboseOnLifecycleKeyword()
    {
        using var listener = new TestEventListener("Deckle-Hud");

        DeckleHudSource.Log.TranscriptPanelVisibilityChanged(shown: true, side: "Right", chars: 3);

        var ev = Assert.Single(listener.Events);
        Assert.Equal(DeckleHudSource.EvtTranscriptPanelVisibilityChanged, ev.EventId);
        Assert.Equal(12, ev.EventId);
        Assert.Equal(EventLevel.Verbose, ev.Level);
        Assert.True(ev.HasKeyword(Keywords.Lifecycle));
        Assert.Equal(true, ev.Payload?[0]);
        Assert.Equal("Right", ev.Payload?[1]);
        Assert.Equal(3, ev.Payload?[2]);
    }

    // Regression: HUD detail used the bare listener level, which the
    // always-on log listener satisfies, so per-show and per-frame detail
    // reached the log whatever the Windowing verbosity said.
    [Fact]
    public void HudDetailIsRejectedWhileWindowingDetailIsOff()
    {
        OperationalLogAdmission.Configure(static _ => false);
        using var listener = new TestEventListener("Deckle-Hud");

        DeckleHudSource.Log.StateChanged("Hidden", "Recording", "show_recording", 0, 96);
        DeckleHudSource.Log.FadeInStarted("hud", 150, 0, 255);
        DeckleHudSource.Log.ProximityRollup(4200, 525, 100, 240, 64, 12);
        DeckleHudSource.Log.RevealMaskDegraded(10, "COMException", "The parameter is incorrect.");

        var ev = Assert.Single(listener.Events);
        Assert.Equal(DeckleHudSource.EvtRevealMaskDegraded, ev.EventId);
        Assert.Equal(EventLevel.Warning, ev.Level);
    }

    [Fact]
    public void RevealMaskDegradedCarriesItsCauseInTheWarning()
    {
        using var listener = new TestEventListener("Deckle-Hud");

        DeckleHudSource.Log.RevealMaskDegraded(10, "COMException", "The parameter is incorrect.");

        var ev = Assert.Single(listener.Events);
        Assert.Equal(DeckleHudSource.EvtRevealMaskDegraded, ev.EventId);
        Assert.Equal(EventLevel.Warning, ev.Level);
        Assert.True(ev.HasKeyword(Keywords.Lifecycle));
        Assert.Equal(10, ev.Payload?[0]);
        Assert.Equal("COMException", ev.Payload?[1]);
        Assert.Equal("The parameter is incorrect.", ev.Payload?[2]);
    }

    [Fact]
    public void SurfaceCoveredRepairedNamesTheWindowAboveWithoutDetailedLogs()
    {
        OperationalLogAdmission.Configure(static _ => false);
        using var listener = new TestEventListener("Deckle-Hud");

        DeckleHudSource.Log.SurfaceCoveredRepaired("hud", "DeckleFolders", "InputSiteWindowClass");

        var ev = Assert.Single(listener.Events);
        Assert.Equal(DeckleHudSource.EvtSurfaceCoveredRepaired, ev.EventId);
        Assert.Equal(EventLevel.Warning, ev.Level);
        Assert.Equal("hud", ev.Payload?[0]);
        Assert.Equal("DeckleFolders", ev.Payload?[1]);
        Assert.Equal("InputSiteWindowClass", ev.Payload?[2]);
    }

    // The event is written by default, without the detailed logs.
    [Fact]
    public void HudFirstFramePresentedIsWrittenWithoutDetailedLogs()
    {
        OperationalLogAdmission.Configure(static _ => false);
        using var listener = new TestEventListener("Deckle-Hud");

        DeckleHudSource.Log.HudFirstFramePresented("Transcribing", 42);

        var ev = Assert.Single(listener.Events);
        Assert.Equal(DeckleHudSource.EvtHudFirstFramePresented, ev.EventId);
        Assert.Equal(EventLevel.Informational, ev.Level);
        Assert.Equal("Transcribing", ev.Payload?[0]);
        Assert.Equal(42, ev.Payload?[1]);
    }

    // One event per armed state change, however many frames follow.
    [Fact]
    public void FirstFrameProbeWritesOncePerArm()
    {
        OperationalLogAdmission.Configure(static _ => false);
        using var listener = new TestEventListener("Deckle-Hud");
        var probe = new HudFirstFrameProbe();
        long press = System.Diagnostics.Stopwatch.GetTimestamp();

        probe.OnFrame(DeckleHudSource.Log, press);
        probe.Arm("Transcribing", press);
        probe.OnFrame(DeckleHudSource.Log, press + System.Diagnostics.Stopwatch.Frequency / 10);
        probe.OnFrame(DeckleHudSource.Log, press + System.Diagnostics.Stopwatch.Frequency / 5);

        var ev = Assert.Single(listener.Events);
        Assert.Equal("Transcribing", ev.Payload?[0]);
        Assert.Equal(100, ev.Payload?[1]);
        Assert.False(probe.IsArmed);
    }

    [Fact]
    public void FirstFrameProbeReportsOnlyTheLatestStateWhenReArmed()
    {
        using var listener = new TestEventListener("Deckle-Hud");
        var probe = new HudFirstFrameProbe();
        long press = System.Diagnostics.Stopwatch.GetTimestamp();

        probe.Arm("Charging", press);
        probe.Arm("Transcribing", press);
        probe.OnFrame(DeckleHudSource.Log, press);
        probe.Arm("Recording", press);
        probe.Cancel();
        probe.OnFrame(DeckleHudSource.Log, press);

        var ev = Assert.Single(listener.Events);
        Assert.Equal("Transcribing", ev.Payload?[0]);
    }
}
