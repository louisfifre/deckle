using System.Diagnostics.Tracing;
using Deckle.Audio;
using Deckle.Diagnostics;
using Deckle.Diagnostics.Telemetry;
using Deckle.Llm.Rewrite;
using Deckle.TestSupport;
using Xunit;

namespace Deckle.Transcription.Tests;

[Collection(OperationalObservabilityCollection.Name)]
[Trait("Category", "observability")]
public sealed class WhispModelLifecycleTests
{
    private const string Provider = "Deckle-Whisp";

    private static string Field(EventWrittenEventArgs e, string name)
        => Convert.ToString(e.Payload![e.PayloadNames!.IndexOf(name)])!;

    private static bool TravelsInTheLog(EventWrittenEventArgs e)
        => e.Level <= EventLevel.Warning || (e.Tags & ObservationTags.Milestone) != 0;

    private static string MissingPath() =>
        Path.Combine(Path.GetTempPath(), $"deckle-model-{Guid.NewGuid():N}.wav");

    private static async Task RunColdBatchAsync(
        TranscriptionEngine engine, TestEventListener listener)
    {
        var finished = new TaskCompletionSource<TranscriptionOutcome>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        void OnFinished(TranscriptionOutcome outcome) => finished.TrySetResult(outcome);
        engine.TranscriptionFinished += OnFinished;
        try
        {
            engine.EnqueueFileTranscriptions([MissingPath()]);
            await finished.Task.WaitAsync(
                TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        }
        finally
        {
            engine.TranscriptionFinished -= OnFinished;
        }

        int warmupEnds = 0;
        DateTime deadline = DateTime.UtcNow.AddSeconds(10);
        int expected = listener.Events.Count(e => e.EventId == DeckleWhispSource.EvtWarmupStart);
        while (DateTime.UtcNow < deadline)
        {
            warmupEnds = listener.Events.Count(IsWarmupEnd);
            if (warmupEnds >= expected && !engine.IsBusy) return;
            await Task.Delay(20, TestContext.Current.CancellationToken);
        }
        Assert.Fail("The warmup did not end.");
    }

    private static bool IsWarmupEnd(EventWrittenEventArgs e)
        => e.EventId is DeckleWhispSource.EvtWarmupComplete
            or DeckleWhispSource.EvtWarmupCancelled
            or DeckleWhispSource.EvtWarmupFailed;

    [Fact]
    public async Task AColdLoadAndItsWarmupEachPairTheirStartAndEndInTheLog()
    {
        using var listener = new TestEventListener(Provider);
        using var engine = new TranscriptionEngine(new FakeHost(), new ScriptedBackend(loadFails: false));

        await RunColdBatchAsync(engine, listener);

        EventWrittenEventArgs[] logged = listener.Events.Where(TravelsInTheLog).ToArray();
        EventWrittenEventArgs loading = Assert.Single(
            logged, e => e.EventId == DeckleWhispSource.EvtModelLoading);
        EventWrittenEventArgs loaded = Assert.Single(
            logged, e => e.EventId == DeckleWhispSource.EvtModelLoaded);
        Assert.Equal(Field(loading, WorkId.FieldName), Field(loaded, WorkId.FieldName));
        Assert.Equal("35", Field(loaded, "load_ms"));
        Assert.Equal("scripted", Field(loaded, "device"));

        EventWrittenEventArgs warmupStart = Assert.Single(
            logged, e => e.EventId == DeckleWhispSource.EvtWarmupStart);
        EventWrittenEventArgs warmupEnd = Assert.Single(
            logged, e => e.EventId == DeckleWhispSource.EvtWarmupComplete);
        Assert.Equal(Field(warmupStart, WorkId.FieldName), Field(warmupEnd, WorkId.FieldName));
        Assert.NotEqual(Field(loading, WorkId.FieldName), Field(warmupStart, WorkId.FieldName));
        Assert.True(long.Parse(Field(warmupEnd, "elapsed_ms")) >= 0);
    }

    [Fact]
    [Trait("Category", "regression")]
    public async Task AModelThatStaysUnavailableIsOneIncidentAndItsRecoveryRepeatsTheIncidentId()
    {
        using var listener = new TestEventListener(Provider);
        var backend = new ScriptedBackend(loadFails: true);
        using var engine = new TranscriptionEngine(new FakeHost(), backend);

        await RunColdBatchAsync(engine, listener);
        await RunColdBatchAsync(engine, listener);
        backend.LoadFails = false;
        await RunColdBatchAsync(engine, listener);

        EventWrittenEventArgs[] logged = listener.Events.Where(TravelsInTheLog).ToArray();

        EventWrittenEventArgs loading = Assert.Single(
            logged, e => e.EventId == DeckleWhispSource.EvtModelLoading);
        EventWrittenEventArgs unavailable = Assert.Single(
            logged, e => e.EventId == DeckleWhispSource.EvtModelUnavailable);
        Assert.Equal(EventLevel.Error, unavailable.Level);
        Assert.Equal(Field(loading, WorkId.FieldName), Field(unavailable, WorkId.FieldName));
        Assert.Equal("file_not_found", Field(unavailable, "reason"));
        Assert.EndsWith("vocab.txt", Field(unavailable, "model_path"));
        Assert.Equal("True", Field(unavailable, "use_gpu"));

        Assert.Equal(
            2,
            listener.Events.Count(e => e.EventId == DeckleWhispSource.EvtModelLoadRetrying));
        Assert.DoesNotContain(logged, e => e.EventId == DeckleWhispSource.EvtModelLoadRetrying);
        Assert.DoesNotContain(logged, e => e.EventId == DeckleWhispSource.EvtModelLoadRetryFailed);

        EventWrittenEventArgs recovered = Assert.Single(
            logged, e => e.EventId == DeckleWhispSource.EvtModelRecovered);
        Assert.Equal(Field(unavailable, WorkId.FieldName), Field(recovered, WorkId.FieldName));
        Assert.Equal("scripted", Field(recovered, "device"));
        Assert.DoesNotContain(logged, e => e.EventId == DeckleWhispSource.EvtModelLoaded);
    }

    [Fact]
    public async Task AModelThatCannotLoadIsAUserIncidentUntilALoadSucceeds()
    {
        UserIncidentRegistry.Instance.Close(UserIncidents.SpeechModel);
        using var listener = new TestEventListener(Provider);
        var backend = new ScriptedBackend(loadFails: true);
        using var engine = new TranscriptionEngine(new FakeHost(), backend);

        await RunColdBatchAsync(engine, listener);

        UserIncident incident = Assert.Single(
            UserIncidentRegistry.Instance.Snapshot(), i => i.Id == UserIncidents.SpeechModel);
        Assert.Equal("file_not_found", incident.Reason);

        backend.LoadFails = false;
        await RunColdBatchAsync(engine, listener);

        Assert.False(UserIncidentRegistry.Instance.IsOpen(UserIncidents.SpeechModel));
    }

    [Fact]
    [Trait("Category", "regression")]
    public async Task AWarmupThatCannotLoadTheModelEndsInAWarningWithTheStartsId()
    {
        using var listener = new TestEventListener(Provider);
        using var engine = new TranscriptionEngine(
            new FakeHost(), new ScriptedBackend(loadFails: true));

        await RunColdBatchAsync(engine, listener);

        EventWrittenEventArgs warmupStart = Assert.Single(
            listener.Events, e => e.EventId == DeckleWhispSource.EvtWarmupStart);
        Assert.True(TravelsInTheLog(warmupStart));
        EventWrittenEventArgs failed = Assert.Single(
            listener.Events, e => e.EventId == DeckleWhispSource.EvtWarmupFailed);
        Assert.Equal(EventLevel.Warning, failed.Level);
        Assert.Equal(Field(warmupStart, WorkId.FieldName), Field(failed, WorkId.FieldName));
        Assert.Equal("model_load_failed", Field(failed, "reason"));
    }

    [Fact]
    [Trait("Category", "regression")]
    public void AFailedIdleUnloadIsADegradationNotAStop()
    {
        using var listener = new TestEventListener(Provider);

        DeckleWhispSource.Log.ModelIdleUnloadFailed("InvalidOperationException", "x");

        EventWrittenEventArgs failed = Assert.Single(listener.Events);
        Assert.Equal(DeckleWhispSource.EvtModelIdleUnloadFailed, failed.EventId);
        Assert.Equal(EventLevel.Warning, failed.Level);
    }

    private sealed class FakeHost : ITranscriptionEngineHost
    {
        public TranscriptionSettings Transcription { get; } = new();
        public CaptureSettings Audio { get; } = new();
        public TelemetrySettings Telemetry { get; } = new();
        public LlmSettings Llm { get; } = new();
        public string ResolveModelsDirectory() => Path.GetTempPath();
    }

    private sealed class ScriptedBackend(bool loadFails) : IAsrBackend
    {
        private volatile bool _loaded;

        public bool LoadFails { get; set; } = loadFails;
        public string Name => "scripted";
        public bool IsModelLoaded => _loaded;
        public string? DetectedAccelerator => "scripted";

        public Task<ModelLoadResult> LoadModelAsync(CancellationToken ct)
        {
            if (LoadFails)
                return Task.FromResult(new ModelLoadResult(
                    false, 0, null, "file_not_found", @"C:\data\models\parakeet-tdt-0.6b-v3-ultra\vocab.txt", GpuRequested: true));
            _loaded = true;
            return Task.FromResult(new ModelLoadResult(true, 35, "scripted", null));
        }

        public void UnloadModel() => _loaded = false;

        public Task<TranscriptionResult> TranscribeAsync(
            ReadOnlyMemory<float> pcmSamples,
            Action<TranscriptionSegment>? segmentSink,
            CancellationToken ct,
            TranscriptionContext? context = null) =>
            Task.FromResult(new TranscriptionResult([], "", 0, 0, false, 0));

        public void Dispose() { }
    }
}
