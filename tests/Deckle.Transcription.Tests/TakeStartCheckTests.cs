using System.Diagnostics;
using System.Diagnostics.Tracing;
using Deckle.TestSupport;
using Deckle.Transcription;
using Xunit;
using Deckle.Localization;

namespace Deckle.Transcription.Tests;

[Collection(OperationalObservabilityCollection.Name)]
[Trait("Category", "regression")]
public sealed class TakeStartCheckTests
{
    private const string Provider = "Deckle-Whisp";

    private static string Field(EventWrittenEventArgs e, string name)
        => Convert.ToString(e.Payload![e.PayloadNames!.IndexOf(name)])!;

    private static EventWrittenEventArgs[] Named(TestEventListener listener, string name)
        => listener.Events.Where(e => e.EventName == name).ToArray();

    private static EventWrittenEventArgs[] Replacements(TestEventListener listener)
        => Named(listener, nameof(DeckleWhispSource.UserFeedbackEmitted))
            .Where(e => Field(e, "role") == "0")
            .ToArray();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AFailedTestIsRetriedOnceFromAReloadedModelAndTheTakeGoesOn(bool throwInsteadOfBadResult)
    {
        CancellationToken testCancellation = TestContext.Current.CancellationToken;
        using var listener = new TestEventListener(Provider);
        var backend = new FlakyBackend(failingCalls: 1, throwInsteadOfBadResult, ["bonjour", "Deckle"]);
        var clipboard = new LiveTranscriptionPipelineTests.RecordingClipboardWriter();
        using var engine = new TranscriptionEngine(
            new LiveTranscriptionPipelineTests.StreamingHost(),
            backend,
            new LiveTranscriptionPipelineTests.ScriptedMicrophoneCapture(utteranceCount: 2),
            clipboard,
            voiceJudges: TestVoiceJudges.AnySound);
        var finished = NewFinishedSignal(engine);
        Task ready = NewReadySignal(engine);

        Assert.Equal(ToggleResult.Started, engine.RequestToggle());
        await backend.AllUtterancesServed.Task.WaitAsync(TimeSpan.FromSeconds(5), testCancellation);
        Assert.Equal(ToggleResult.Stopped, engine.RequestToggle());
        Assert.Equal(
            TranscriptionOutcome.ClipboardOnly,
            await finished.Task.WaitAsync(TimeSpan.FromSeconds(5), testCancellation));
        await ready.WaitAsync(TimeSpan.FromSeconds(5), testCancellation);

        Assert.Equal(1, backend.UnloadCount);
        Assert.Equal(1, backend.LoadCount);
        Assert.Equal("bonjour\n\nDeckle", clipboard.Text);

        Assert.Empty(Named(listener, nameof(DeckleWhispSource.UserFeedbackEmitted)));
        EventWrittenEventArgs failed = Assert.Single(
            Named(listener, nameof(DeckleWhispSource.WarmupTestFailed)));
        Assert.Equal(EventLevel.Warning, failed.Level);
        Assert.Equal("1", Field(failed, "attempt"));
        Assert.Equal(throwInsteadOfBadResult ? "exception" : "bad_result", Field(failed, "reason"));
        Assert.Equal(throwInsteadOfBadResult ? "InvalidOperationException" : "", Field(failed, "ex_type"));
        Assert.Equal(throwInsteadOfBadResult ? "0" : "-1", Field(failed, "result_code"));
        Assert.True(long.Parse(Field(failed, "total_phys_bytes")) > 0);
        Assert.True(long.Parse(Field(failed, "avail_phys_bytes")) > 0);
        Assert.True(long.Parse(Field(failed, "commit_limit_bytes")) > 0);
        Assert.Single(Named(listener, nameof(DeckleWhispSource.WarmupComplete)));
        Assert.Empty(Named(listener, nameof(DeckleWhispSource.WarmupFailed)));

        EventWrittenEventArgs ended = Assert.Single(Named(listener, nameof(DeckleWhispSource.TakeEnded)));
        Assert.Equal(TakeEndReasons.Delivered, Field(ended, "reason"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ATestThatFailsTwiceStopsTheTakeAtOnceWithOneMessage(bool throwInsteadOfBadResult)
    {
        CancellationToken testCancellation = TestContext.Current.CancellationToken;
        using var listener = new TestEventListener(Provider);
        var backend = new FlakyBackend(failingCalls: 2, throwInsteadOfBadResult, ["bonjour", "Deckle"]);
        var capture = new LiveTranscriptionPipelineTests.ScriptedMicrophoneCapture(utteranceCount: 2);
        var clipboard = new LiveTranscriptionPipelineTests.RecordingClipboardWriter();
        using var engine = new TranscriptionEngine(
            new LiveTranscriptionPipelineTests.StreamingHost(),
            backend,
            capture,
            clipboard,
            voiceJudges: TestVoiceJudges.AnySound);
        var finished = NewFinishedSignal(engine);
        Task ready = NewReadySignal(engine);

        long started = Stopwatch.GetTimestamp();
        Assert.Equal(ToggleResult.Started, engine.RequestToggle());

        Assert.Equal(
            TranscriptionOutcome.None,
            await finished.Task.WaitAsync(TimeSpan.FromSeconds(4), testCancellation));
        await ready.WaitAsync(TimeSpan.FromSeconds(5), testCancellation);

        Assert.True(capture.RecordToken.IsCancellationRequested);
        TimeSpan untilCaptureStopped = Stopwatch.GetElapsedTime(started, capture.StopObservedTimestamp);
        Assert.True(
            untilCaptureStopped < TimeSpan.FromSeconds(3),
            $"The capture stopped {untilCaptureStopped.TotalMilliseconds:F0} ms after the start.");

        Assert.Equal(2, backend.CallCount);
        Assert.Equal(1, backend.UnloadCount);
        Assert.Equal(1, backend.LoadCount);
        Assert.Equal(0, clipboard.WriteCount);

        EventWrittenEventArgs message = Assert.Single(Replacements(listener));
        Assert.Equal("2", Field(message, "severity"));
        Assert.Equal(Loc.Get("Engine_TranscriptionUnavailable_Title"), Field(message, "title"));
        Assert.Equal(Loc.Get("Engine_TranscriptionUnavailable_Body"), Field(message, "body"));
        Assert.Single(Named(listener, nameof(DeckleWhispSource.UserFeedbackEmitted)));

        EventWrittenEventArgs ended = Assert.Single(Named(listener, nameof(DeckleWhispSource.TakeEnded)));
        Assert.Equal(TakeOutcomes.Failed, Field(ended, "outcome"));
        Assert.Equal(TakeEndReasons.TranscriptionUnavailable, Field(ended, "reason"));
        Assert.Empty(Named(listener, nameof(DeckleWhispSource.PipelineCrashed)));

        EventWrittenEventArgs[] attempts = Named(listener, nameof(DeckleWhispSource.WarmupTestFailed));
        Assert.Equal(["1", "2"], attempts.Select(e => Field(e, "attempt")).ToArray());
        EventWrittenEventArgs warmupFailed = Assert.Single(
            Named(listener, nameof(DeckleWhispSource.WarmupFailed)));
        Assert.Equal("test_failed", Field(warmupFailed, "reason"));
    }

    [Fact]
    public async Task AStopPressedBeforeTheSecondTestFailsStillEndsWithTheMessage()
    {
        CancellationToken testCancellation = TestContext.Current.CancellationToken;
        using var listener = new TestEventListener(Provider);
        var backend = new FlakyBackend(failingCalls: 2, throwInsteadOfBadResult: true, ["bonjour"])
        {
            HoldSecondFailure = new ManualResetEventSlim(false),
        };
        using var engine = new TranscriptionEngine(
            new LiveTranscriptionPipelineTests.StreamingHost(),
            backend,
            new LiveTranscriptionPipelineTests.ScriptedMicrophoneCapture(utteranceCount: 1),
            new LiveTranscriptionPipelineTests.RecordingClipboardWriter(),
            voiceJudges: TestVoiceJudges.AnySound);
        var finished = NewFinishedSignal(engine);
        Task ready = NewReadySignal(engine);

        Assert.Equal(ToggleResult.Started, engine.RequestToggle());
        await backend.SecondTestReached.Task.WaitAsync(TimeSpan.FromSeconds(5), testCancellation);
        Assert.Equal(ToggleResult.Stopped, engine.RequestToggle());
        backend.HoldSecondFailure.Set();

        Assert.Equal(
            TranscriptionOutcome.None,
            await finished.Task.WaitAsync(TimeSpan.FromSeconds(5), testCancellation));
        await ready.WaitAsync(TimeSpan.FromSeconds(5), testCancellation);

        Assert.Single(Replacements(listener));
        EventWrittenEventArgs ended = Assert.Single(Named(listener, nameof(DeckleWhispSource.TakeEnded)));
        Assert.Equal(TakeEndReasons.TranscriptionUnavailable, Field(ended, "reason"));
    }

    [Fact]
    public async Task TheMonolithicPipelineEndsWithTheSameMessageAndReason()
    {
        CancellationToken testCancellation = TestContext.Current.CancellationToken;
        using var listener = new TestEventListener(Provider);
        var backend = new FlakyBackend(failingCalls: 2, throwInsteadOfBadResult: true, ["bonjour"]);
        var host = new LiveTranscriptionPipelineTests.StreamingHost();
        host.Transcription.Streaming.Strategy = PipelineStrategyKind.Monolithic;
        var clipboard = new LiveTranscriptionPipelineTests.RecordingClipboardWriter();
        using var engine = new TranscriptionEngine(
            host,
            backend,
            new LiveTranscriptionPipelineTests.ScriptedMicrophoneCapture(utteranceCount: 1),
            clipboard,
            voiceJudges: TestVoiceJudges.AnySound);
        var finished = NewFinishedSignal(engine);
        Task ready = NewReadySignal(engine);

        Assert.Equal(ToggleResult.Started, engine.RequestToggle());
        await backend.SecondFailureReturned.Task.WaitAsync(TimeSpan.FromSeconds(5), testCancellation);
        Assert.Equal(ToggleResult.Stopped, engine.RequestToggle());

        Assert.Equal(
            TranscriptionOutcome.None,
            await finished.Task.WaitAsync(TimeSpan.FromSeconds(5), testCancellation));
        await ready.WaitAsync(TimeSpan.FromSeconds(5), testCancellation);

        Assert.Equal(2, backend.CallCount);
        Assert.Equal(0, clipboard.WriteCount);
        EventWrittenEventArgs message = Assert.Single(Replacements(listener));
        Assert.Equal(Loc.Get("Engine_TranscriptionUnavailable_Title"), Field(message, "title"));
        EventWrittenEventArgs ended = Assert.Single(Named(listener, nameof(DeckleWhispSource.TakeEnded)));
        Assert.Equal(TakeOutcomes.Failed, Field(ended, "outcome"));
        Assert.Equal(TakeEndReasons.TranscriptionUnavailable, Field(ended, "reason"));
        Assert.Empty(Named(listener, nameof(DeckleWhispSource.PipelineCrashed)));
    }

    [Fact]
    public async Task AFileBatchWhoseTestFailsTwiceStopsAfterTheFirstFileWithOneMessage()
    {
        CancellationToken testCancellation = TestContext.Current.CancellationToken;
        string directory = Path.Combine(Path.GetTempPath(), $"deckle-take-start-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            string[] files = [WriteWav(directory, "first"), WriteWav(directory, "second"), WriteWav(directory, "third")];
            using var listener = new TestEventListener(Provider);
            var backend = new FlakyBackend(failingCalls: 2, throwInsteadOfBadResult: true, []);
            using var engine = new TranscriptionEngine(
                new LiveTranscriptionPipelineTests.StreamingHost(), backend);
            var finished = NewFinishedSignal(engine);
            Task ready = NewReadySignal(engine);
            int finishes = 0;
            engine.TranscriptionFinished += _ => Interlocked.Increment(ref finishes);

            Assert.Equal(3, engine.EnqueueFileTranscriptions(files));
            Assert.Equal(
                TranscriptionOutcome.None,
                await finished.Task.WaitAsync(TimeSpan.FromSeconds(15), testCancellation));
            await ready.WaitAsync(TimeSpan.FromSeconds(5), testCancellation);

            EventWrittenEventArgs message = Assert.Single(
                Named(listener, nameof(DeckleWhispSource.UserFeedbackEmitted)));
            Assert.Equal("0", Field(message, "role"));
            Assert.Equal(Loc.Get("Engine_TranscriptionUnavailable_Title"), Field(message, "title"));
            Assert.Single(Named(listener, nameof(DeckleWhispSource.FileTranscriptionFailed)));
            EventWrittenEventArgs ended = Assert.Single(Named(listener, nameof(DeckleWhispSource.TakeEnded)));
            Assert.Equal(TakeEndReasons.TranscriptionUnavailable, Field(ended, "reason"));
            Assert.Equal(1, Volatile.Read(ref finishes));
            EventWrittenEventArgs aborted = Assert.Single(
                Named(listener, nameof(DeckleWhispSource.FileTranscriptionBatchAborted)));
            Assert.Equal("failed", Field(aborted, "outcome"));
            Assert.Empty(Named(listener, nameof(DeckleWhispSource.PipelineCrashed)));

            Assert.Equal(2, backend.CallCount);
            Assert.False(engine.IsBusy);
            Assert.Empty(Directory.GetFiles(directory, "*.txt"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task ATakeStartedDuringAnIdleUnloadWaitsForTheFreeBeforeItsTest()
    {
        CancellationToken testCancellation = TestContext.Current.CancellationToken;
        var backend = new SlowUnloadBackend();
        using var engine = new TranscriptionEngine(
            new LiveTranscriptionPipelineTests.StreamingHost(),
            backend,
            new LiveTranscriptionPipelineTests.ScriptedMicrophoneCapture(utteranceCount: 0),
            new LiveTranscriptionPipelineTests.RecordingClipboardWriter(),
            voiceJudges: TestVoiceJudges.AnySound);
        var finished = NewFinishedSignal(engine);
        Task ready = NewReadySignal(engine);

        var idleUnload = typeof(TranscriptionEngine).GetMethod(
            "UnloadModel", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        Task unload = Task.Run(() => idleUnload.Invoke(engine, null), testCancellation);
        await backend.UnloadEntered.Task.WaitAsync(TimeSpan.FromSeconds(5), testCancellation);

        Assert.Equal(ToggleResult.Started, engine.RequestToggle());

        await Task.Delay(500, testCancellation);
        Assert.False(backend.TranscribedDuringUnload);
        Assert.Equal(0, backend.CallCount);

        backend.ReleaseUnload.Set();
        await unload.WaitAsync(TimeSpan.FromSeconds(5), testCancellation);
        await backend.Transcribed.Task.WaitAsync(TimeSpan.FromSeconds(5), testCancellation);

        Assert.Equal(ToggleResult.Stopped, engine.RequestToggle());
        await finished.Task.WaitAsync(TimeSpan.FromSeconds(5), testCancellation);
        await ready.WaitAsync(TimeSpan.FromSeconds(5), testCancellation);

        Assert.False(backend.TranscribedDuringUnload);
        Assert.Equal(1, backend.LoadCount);
        Assert.Equal(1, backend.CallCount);
    }

    private static TaskCompletionSource<TranscriptionOutcome> NewFinishedSignal(TranscriptionEngine engine)
    {
        var finished = new TaskCompletionSource<TranscriptionOutcome>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        engine.TranscriptionFinished += outcome => finished.TrySetResult(outcome);
        return finished;
    }

    private static Task NewReadySignal(TranscriptionEngine engine)
    {
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        engine.StatusChanged += status =>
        {
            if (status == Loc.Get("Status_Ready")) ready.TrySetResult();
        };
        return ready.Task;
    }

    private static string WriteWav(string directory, string name)
    {
        const int rate = 16_000;
        const int samples = rate;
        string path = Path.Combine(directory, name + ".wav");
        using var stream = File.Create(path);
        using var writer = new BinaryWriter(stream);
        writer.Write("RIFF"u8);
        writer.Write(36 + samples * 2);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(rate);
        writer.Write(rate * 2);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(samples * 2);
        for (int i = 0; i < samples; i++)
            writer.Write((short)(Math.Sin(2 * Math.PI * 440 * i / rate) * 0.3 * short.MaxValue));
        return path;
    }

    private sealed class SlowUnloadBackend : IAsrBackend
    {
        private volatile bool _loaded = true;
        private volatile bool _unloading;
        private int _callCount;
        private int _loadCount;

        public TaskCompletionSource UnloadEntered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Transcribed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public ManualResetEventSlim ReleaseUnload { get; } = new(false);
        public volatile bool TranscribedDuringUnload;

        public string Name => "slow-unload";
        public bool IsModelLoaded => _loaded;
        public string? DetectedAccelerator => "test";
        public int CallCount => Volatile.Read(ref _callCount);
        public int LoadCount => Volatile.Read(ref _loadCount);

        public Task<ModelLoadResult> LoadModelAsync(CancellationToken ct)
        {
            Interlocked.Increment(ref _loadCount);
            _loaded = true;
            return Task.FromResult(new ModelLoadResult(true, 0, "test", null));
        }

        public void UnloadModel()
        {
            _unloading = true;
            UnloadEntered.TrySetResult();
            ReleaseUnload.Wait(TimeSpan.FromSeconds(10));
            _loaded = false;
            _unloading = false;
        }

        public Task<TranscriptionResult> TranscribeAsync(
            ReadOnlyMemory<float> pcmSamples,
            Action<TranscriptionSegment>? segmentSink,
            CancellationToken ct,
            TranscriptionContext? context = null)
        {
            if (_unloading) TranscribedDuringUnload = true;
            Interlocked.Increment(ref _callCount);
            Transcribed.TrySetResult();
            return Task.FromResult(new TranscriptionResult([], "", 0, 0, false, 0));
        }

        public void Dispose() { }
    }

    private sealed class FlakyBackend : IAsrBackend
    {
        private readonly int _failingCalls;
        private readonly bool _throw;
        private readonly IReadOnlyList<string> _utterances;
        private volatile bool _loaded = true;
        private int _callCount;
        private int _unloadCount;
        private int _loadCount;

        public FlakyBackend(int failingCalls, bool throwInsteadOfBadResult, IReadOnlyList<string> utterances)
        {
            _failingCalls = failingCalls;
            _throw = throwInsteadOfBadResult;
            _utterances = utterances;
        }

        public ManualResetEventSlim? HoldSecondFailure { get; init; }

        public TaskCompletionSource AllUtterancesServed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource SecondTestReached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource SecondFailureReturned { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public string Name => "flaky";
        public bool IsModelLoaded => _loaded;
        public string? DetectedAccelerator => "test";
        public int CallCount => Volatile.Read(ref _callCount);
        public int UnloadCount => Volatile.Read(ref _unloadCount);
        public int LoadCount => Volatile.Read(ref _loadCount);

        public Task<ModelLoadResult> LoadModelAsync(CancellationToken ct)
        {
            Interlocked.Increment(ref _loadCount);
            _loaded = true;
            return Task.FromResult(new ModelLoadResult(true, 0, "test", null));
        }

        public void UnloadModel()
        {
            Interlocked.Increment(ref _unloadCount);
            _loaded = false;
        }

        public Task<TranscriptionResult> TranscribeAsync(
            ReadOnlyMemory<float> pcmSamples,
            Action<TranscriptionSegment>? segmentSink,
            CancellationToken ct,
            TranscriptionContext? context = null)
        {
            int call = Interlocked.Increment(ref _callCount) - 1;

            if (call < _failingCalls)
            {
                if (call == 1)
                {
                    SecondTestReached.TrySetResult();
                    HoldSecondFailure?.Wait(TimeSpan.FromSeconds(5));
                }

                try
                {
                    if (_throw)
                        throw new InvalidOperationException("simulated native failure");
                    return Task.FromResult(new TranscriptionResult(
                        Array.Empty<TranscriptionSegment>(), "", 0, 0, false, -1, "native_error"));
                }
                finally
                {
                    if (call == 1) SecondFailureReturned.TrySetResult();
                }
            }

            int utterance = call - _failingCalls - 1;
            if (utterance < 0)
                return Task.FromResult(new TranscriptionResult([], "", 0, 0, false, 0));

            string text = _utterances[utterance];
            var segment = new TranscriptionSegment(text, 0, 10, 1f, 0f);
            segmentSink?.Invoke(segment);
            if (utterance == _utterances.Count - 1)
                AllUtterancesServed.TrySetResult();
            return Task.FromResult(new TranscriptionResult([segment], text, 1, 0, false, 0));
        }

        public void Dispose() { }
    }
}
