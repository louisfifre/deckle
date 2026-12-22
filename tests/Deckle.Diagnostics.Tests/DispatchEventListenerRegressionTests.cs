using System.Diagnostics.Tracing;
using Deckle.TestSupport;
using Xunit;

namespace Deckle.Diagnostics.Tests;

[Trait("Category", "regression")]
[Collection(DiagnosticsProviderCollection.Name)]
public sealed class DispatchEventListenerRegressionTests
{
    [EventSource(Name = "Deckle-DispatchRegressionTests")]
    private sealed class TestSource : EventSource
    {
        public static readonly TestSource Log = new();

        private TestSource() { }

        [Event(1, Level = EventLevel.Informational, Message = "Value {0}")]
        public void ValueObserved(string value)
        {
            if (IsEnabled()) WriteEvent(1, value);
        }
    }

    [EventSource(Name = "Deckle-DispatchBrokenTemplateTests")]
    private sealed class BrokenTemplateSource : EventSource
    {
        public static readonly BrokenTemplateSource Log = new();

        private BrokenTemplateSource() { }

        [Event(1, Level = EventLevel.Informational, Message = "Value {0} and {1}")]
        public void ValueObserved(string value)
        {
            if (IsEnabled()) WriteEvent(1, value);
        }
    }

    private sealed class CollectingSink : ILogSink
    {
        public List<EventEntry> Entries { get; } = [];

        public bool Wants(EventEntry entry) => entry.Provider == "Deckle-DispatchBrokenTemplateTests";

        public void Write(EventEntry entry) => Entries.Add(entry);
    }

    private sealed class ThrowingSink : ILogSink
    {
        public bool Wants(EventEntry entry) => entry.Provider == "Deckle-DispatchRegressionTests";

        public void Write(EventEntry entry) => throw new InvalidOperationException("sink down at replay");
    }

    [Fact]
    public void A_sink_fault_during_boot_replay_is_reported_without_waiting_for_a_later_event()
    {
        using var dispatch = new DispatchEventListener();
        using var reports = new TestEventListener("Deckle-Diagnostics");
        TestSource.Log.ValueObserved("replayed to a sink that throws");

        dispatch.AddSink(new ThrowingSink(), replayBoot: true);

        EventWrittenEventArgs opened = Assert.Single(
            reports.Events.Where(e => e.EventName == "SinkFaulted"
                && Equals(e.Payload?[0], nameof(ThrowingSink))));
        Assert.Equal(nameof(InvalidOperationException), opened.Payload![1]);
    }

    [Fact]
    public void A_message_template_that_cannot_be_formatted_is_reported_once_and_the_row_still_arrives()
    {
        using var dispatch = new DispatchEventListener();
        dispatch.CompleteBoot();
        using var reports = new TestEventListener("Deckle-Diagnostics");
        var sink = new CollectingSink();
        dispatch.AddSink(sink);

        BrokenTemplateSource.Log.ValueObserved("first");
        BrokenTemplateSource.Log.ValueObserved("second");

        Assert.Equal(2, sink.Entries.Count);
        Assert.All(sink.Entries, e => Assert.Null(e.FormattedMessage));
        Assert.Equal("first", sink.Entries[0].Payload["value"]);

        EventWrittenEventArgs report = Assert.Single(
            reports.Events.Where(e => e.EventName == "MessageTemplateBroken"
                && Equals(e.Payload?[0], "Deckle-DispatchBrokenTemplateTests")));
        Assert.Equal("ValueObserved", report.Payload![1]);
        Assert.Equal(nameof(FormatException), report.Payload[2]);
    }

    [EventSource(Name = "Deckle-DispatchUntaughtPathTests")]
    private sealed class UntaughtPathSource : EventSource
    {
        public static readonly UntaughtPathSource Log = new();

        private UntaughtPathSource() { }

        [Event(1, Level = EventLevel.Warning, Message = "Failed on {0}: {1}")]
        public void OperationFailed(string path, string ex_message)
        {
            if (IsEnabled()) WriteEvent(1, path, ex_message);
        }
    }

    private sealed class UntaughtPathSink : ILogSink
    {
        public List<EventEntry> Entries { get; } = [];

        public bool Wants(EventEntry entry) => entry.Provider == "Deckle-DispatchUntaughtPathTests";

        public void Write(EventEntry entry) => Entries.Add(entry);
    }

    [Fact]
    public void A_path_logged_by_a_provider_that_never_redacts_reaches_the_sinks_without_the_account_name()
    {
        string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        using var dispatch = new DispatchEventListener();
        dispatch.CompleteBoot();
        var sink = new UntaughtPathSink();
        dispatch.AddSink(sink);

        UntaughtPathSource.Log.OperationFailed(
            Path.Combine(profile, "Documents", "take.wav"),
            $"Access to the path '{profile}\\Documents\\take.wav' is denied.");

        EventEntry entry = Assert.Single(sink.Entries);
        Assert.Equal(@"%USERPROFILE%\Documents\take.wav", entry.Payload["path"]);
        Assert.Equal(@"Access to the path '%USERPROFILE%\Documents\take.wav' is denied.", entry.Payload["ex_message"]);
        Assert.DoesNotContain(profile, entry.FormattedMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Listeners_and_providers_created_at_the_same_time_never_wait_on_each_other()
    {
        using var existing = new EventSource("Deckle-DispatchConstructionExisting");
        using var start = new Barrier(2);

        var listeners = new Thread(() =>
        {
            start.SignalAndWait();
            for (int i = 0; i < 2000; i++) new DispatchEventListener().Dispose();
        }) { IsBackground = true };
        var providers = new Thread(() =>
        {
            start.SignalAndWait();
            for (int i = 0; i < 2000; i++) new EventSource($"Deckle-DispatchConstruction{i}").Dispose();
        }) { IsBackground = true };

        listeners.Start();
        providers.Start();

        // A deadlock here holds the runtime's process-wide listener lock, so every other test would hang after a plain failure
        if (!listeners.Join(TimeSpan.FromSeconds(60)) || !providers.Join(TimeSpan.FromSeconds(60)))
            Environment.FailFast("DispatchEventListener deadlocked with a provider created during its construction");
    }
}
