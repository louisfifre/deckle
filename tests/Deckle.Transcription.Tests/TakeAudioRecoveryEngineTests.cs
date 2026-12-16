using System.Diagnostics.Tracing;
using Deckle.Audio;
using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.TestSupport;
using Xunit;
using static Deckle.Transcription.Tests.LiveTranscriptionPipelineTests;
using Deckle.Localization;

namespace Deckle.Transcription.Tests;

[Collection(OperationalObservabilityCollection.Name)]
[Trait("Category", "integration")]
public sealed class TakeAudioRecoveryEngineTests : IDisposable
{
    private static readonly int TwoUtteranceTake = ScriptedMicrophoneCapture.TakeSamples(2);

    private readonly string _root =
        Path.Combine(AppContext.BaseDirectory, $"take-audio-engine-{Guid.NewGuid():N}");

    private TakeAudioRecoveryStore NewStore() => new(Path.Combine(_root, "take-audio.dat"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task TheAudioIsOnDiskWhileTheTakeRuns()
    {
        CancellationToken testCancellation = TestContext.Current.CancellationToken;
        TakeAudioRecoveryStore store = NewStore();
        var backend = new SequencedBackend([TestInference, "un", "deux", "trois"]);
        using var engine = new TranscriptionEngine(
            new StreamingHost(),
            backend,
            new ScriptedMicrophoneCapture(utteranceCount: 3),
            new RecordingClipboardWriter(),
            takeAudio: store,
            voiceJudges: TestVoiceJudges.AnySound);

        Assert.Equal(ToggleResult.Started, engine.RequestToggle());
        await backend.AllCallsCompleted.Task.WaitAsync(TimeSpan.FromSeconds(5), testCancellation);

        int seconds = ScriptedMicrophoneCapture.TakeSamples(3) / 16_000;
        TakeAudioRead read = default;
        for (int i = 0; i < 100 && read.Records < seconds; i++)
        {
            read = store.TryRead();
            if (read.Records < seconds) await Task.Delay(50, testCancellation);
        }

        Assert.True(store.Exists);
        Assert.Equal(seconds, read.Records);
        Assert.Equal(seconds * 16_000, read.Samples.Length);

        Assert.Equal(ToggleResult.Stopped, engine.RequestToggle());
    }

    [Fact]
    public async Task ADeliveredTakeLeavesNoAudioBehind()
    {
        CancellationToken testCancellation = TestContext.Current.CancellationToken;
        TakeAudioRecoveryStore store = NewStore();
        var backend = new SequencedBackend([TestInference, "bonjour", "Deckle"]);
        using var engine = new TranscriptionEngine(
            new StreamingHost(),
            backend,
            new ScriptedMicrophoneCapture(utteranceCount: 2),
            new RecordingClipboardWriter(),
            takeAudio: store,
            voiceJudges: TestVoiceJudges.AnySound);

        await RunOneTakeAsync(engine, backend, testCancellation);

        Assert.False(store.Exists);
    }

    [Fact]
    public async Task ATakeWithoutSpeechLeavesNoAudioBehind()
    {
        CancellationToken testCancellation = TestContext.Current.CancellationToken;
        TakeAudioRecoveryStore store = NewStore();
        using var engine = new TranscriptionEngine(
            new StreamingHost(),
            new SequencedBackend([TestInference]),
            new ScriptedMicrophoneCapture(utteranceCount: 0),
            new RecordingClipboardWriter(),
            takeAudio: store,
            voiceJudges: TestVoiceJudges.AnySound);

        TranscriptionOutcome outcome = await RunTakeAsync(engine, calls: null, testCancellation);

        Assert.Equal(TranscriptionOutcome.None, outcome);
        Assert.False(store.Exists);
    }

    [Fact]
    [Trait("Category", "regression")]
    public async Task AMicrophoneErrorKeepsTheWholeTakeAudio()
    {
        CancellationToken testCancellation = TestContext.Current.CancellationToken;
        TakeAudioRecoveryStore store = NewStore();
        var backend = new SequencedBackend([TestInference, "bonjour", "Deckle"]);
        var clipboard = new RecordingClipboardWriter();
        using var engine = new TranscriptionEngine(
            new StreamingHost(),
            backend,
            new ScriptedMicrophoneCapture(utteranceCount: 2, CaptureOutcome.MicError),
            clipboard,
            takeAudio: store,
            voiceJudges: TestVoiceJudges.AnySound);

        TranscriptionOutcome outcome = await RunTakeAsync(engine, backend.AllCallsCompleted.Task, testCancellation);

        Assert.Equal(TranscriptionOutcome.None, outcome);
        Assert.Equal(0, clipboard.WriteCount);

        TakeAudioRead read = store.TryRead();
        Assert.Equal(TakeAudioReadStatus.Restored, read.Status);
        Assert.False(read.TailLost);
        Assert.Equal(TwoUtteranceTake, read.Samples.Length);
        Assert.Equal(0f, read.Samples[0]);
        Assert.Equal(0.1f, read.Samples[5_600 * 16], precision: 4);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [Trait("Category", "regression")]
    public async Task ATakeWhoseModelNeverLoadsKeepsItsAudio(bool stopBeforeTheLoadFails)
    {
        CancellationToken testCancellation = TestContext.Current.CancellationToken;
        TimeSpan timeout = TimeSpan.FromSeconds(5);
        using var listener = new TestEventListener("Deckle-Whisp");
        TakeAudioRecoveryStore store = NewStore();
        using var releaseLoad = new ManualResetEventSlim(false);
        using var releaseCapture = new ManualResetEventSlim(false);
        var backend = new SequencedBackend([], modelLoaded: false, loadFails: true)
        {
            HoldLoad = releaseLoad,
        };
        var capture = new ScriptedMicrophoneCapture(utteranceCount: 2)
        {
            HoldAfterStop = releaseCapture,
        };
        using var engine = new TranscriptionEngine(
            new StreamingHost(),
            backend,
            capture,
            new RecordingClipboardWriter(),
            takeAudio: store,
            voiceJudges: TestVoiceJudges.AnySound);
        var finished = new TaskCompletionSource<TranscriptionOutcome>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        engine.TranscriptionFinished += result => finished.TrySetResult(result);
        engine.StatusChanged += status =>
        {
            if (status == Loc.Get("Status_Ready")) ready.TrySetResult();
        };
        try
        {
            Assert.Equal(ToggleResult.Started, engine.RequestToggle());
            await backend.LoadEntered.Task.WaitAsync(timeout, testCancellation);

            if (stopBeforeTheLoadFails)
            {
                Assert.Equal(ToggleResult.Stopped, engine.RequestToggle());
                releaseLoad.Set();
            }
            else
            {
                releaseLoad.Set();
                await capture.StopObserved.Task.WaitAsync(timeout, testCancellation);
                Assert.Equal(ToggleResult.IgnoredBusy, engine.RequestToggle());
            }
            releaseCapture.Set();

            TranscriptionOutcome outcome = await finished.Task.WaitAsync(timeout, testCancellation);
            await ready.Task.WaitAsync(timeout, testCancellation);

            Assert.Equal(TranscriptionOutcome.None, outcome);
            EventWrittenEventArgs ended = Assert.Single(
                listener.Events, e => e.EventName == nameof(DeckleWhispSource.TakeEnded));
            Assert.Equal(TakeOutcomes.Failed, PayloadOf(ended, "outcome"));
            Assert.Equal(TakeEndReasons.ModelNotLoaded, PayloadOf(ended, "reason"));
            Assert.Equal(TwoUtteranceTake, store.TryRead().Samples.Length);
        }
        finally
        {
            releaseLoad.Set();
            releaseCapture.Set();
            UserIncidentRegistry.Instance.Close(UserIncidents.SpeechModel);
        }
    }

    private static string? PayloadOf(EventWrittenEventArgs e, string name)
        => Convert.ToString(e.Payload![e.PayloadNames!.IndexOf(name)]);

    [Fact]
    [Trait("Category", "regression")]
    public async Task ATakeStoppedByAFailingTestInferenceKeepsItsAudio()
    {
        CancellationToken testCancellation = TestContext.Current.CancellationToken;
        TakeAudioRecoveryStore store = NewStore();
        var clipboard = new RecordingClipboardWriter();
        using var engine = new TranscriptionEngine(
            new StreamingHost(),
            new SequencedBackend([]),
            new ScriptedMicrophoneCapture(utteranceCount: 2),
            clipboard,
            takeAudio: store,
            voiceJudges: TestVoiceJudges.AnySound);
        var finished = new TaskCompletionSource<TranscriptionOutcome>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        engine.TranscriptionFinished += result => finished.TrySetResult(result);

        Assert.Equal(ToggleResult.Started, engine.RequestToggle());

        TranscriptionOutcome outcome = await finished.Task.WaitAsync(
            TimeSpan.FromSeconds(5), testCancellation);

        Assert.Equal(TranscriptionOutcome.None, outcome);
        Assert.Equal(0, clipboard.WriteCount);
        Assert.True(store.Exists);
        Assert.Equal(TwoUtteranceTake, store.TryRead().Samples.Length);
    }

    [Fact]
    [Trait("Category", "regression")]
    public async Task ATakeWhoseBackendFailsOnEveryUtteranceKeepsItsAudio()
    {
        CancellationToken testCancellation = TestContext.Current.CancellationToken;
        TakeAudioRecoveryStore store = NewStore();
        var clipboard = new RecordingClipboardWriter();
        using var engine = new TranscriptionEngine(
            new StreamingHost(),
            new SequencedBackend([TestInference]),
            new ScriptedMicrophoneCapture(utteranceCount: 2),
            clipboard,
            takeAudio: store,
            voiceJudges: TestVoiceJudges.AnySound);

        TranscriptionOutcome outcome = await RunTakeAsync(engine, calls: null, testCancellation);

        Assert.Equal(TranscriptionOutcome.None, outcome);
        Assert.Equal(0, clipboard.WriteCount);
        Assert.Equal(TwoUtteranceTake, store.TryRead().Samples.Length);
    }

    [Fact(Skip = "Weakness (b) reproduced, fix needs a second audio slot: see the comment above.")]
    [Trait("Category", "regression")]
    public async Task APartialTakeKeepsItsAudioForTheFailedPart()
    {
        CancellationToken testCancellation = TestContext.Current.CancellationToken;
        TakeAudioRecoveryStore store = NewStore();
        var clipboard = new RecordingClipboardWriter();
        using var engine = new TranscriptionEngine(
            new StreamingHost(),
            new SequencedBackend([TestInference, "bonjour"]),
            new ScriptedMicrophoneCapture(utteranceCount: 2),
            clipboard,
            takeAudio: store,
            voiceJudges: TestVoiceJudges.AnySound);

        TranscriptionOutcome outcome = await RunTakeAsync(engine, calls: null, testCancellation);

        Assert.NotEqual(TranscriptionOutcome.None, outcome);
        Assert.Equal(1, clipboard.WriteCount);
        Assert.True(store.Exists);
        Assert.Equal(TwoUtteranceTake, store.TryRead().Samples.Length);
    }

    [Fact]
    [Trait("Category", "regression")]
    public async Task DisposingTheEngineMidTakeKeepsTheAudioRecordedSoFar()
    {
        CancellationToken testCancellation = TestContext.Current.CancellationToken;
        TakeAudioRecoveryStore store = NewStore();
        var backend = new SequencedBackend([TestInference, "bonjour", "Deckle"]);
        var engine = new TranscriptionEngine(
            new StreamingHost(),
            backend,
            new ScriptedMicrophoneCapture(utteranceCount: 2),
            new RecordingClipboardWriter(),
            takeAudio: store,
            voiceJudges: TestVoiceJudges.AnySound);

        Assert.Equal(ToggleResult.Started, engine.RequestToggle());
        await backend.AllCallsCompleted.Task.WaitAsync(TimeSpan.FromSeconds(5), testCancellation);

        engine.Dispose();

        Assert.True(store.Exists);
        Assert.Equal(TwoUtteranceTake, store.TryRead().Samples.Length);
    }

    [Fact]
    public async Task AFileTranscriptionNeverCreatesTheTakeAudioFile()
    {
        CancellationToken testCancellation = TestContext.Current.CancellationToken;
        TakeAudioRecoveryStore store = NewStore();
        var backend = new SequencedBackend([TestInference, "un", "deux", "trois", "quatre", "cinq", "six"]);
        string wav = Path.Combine(_root, "source.wav");
        WriteToneWav(wav);
        using var engine = new TranscriptionEngine(
            new StreamingHost(),
            backend,
            new ScriptedMicrophoneCapture(utteranceCount: 0),
            new RecordingClipboardWriter(),
            takeAudio: store,
            voiceJudges: TestVoiceJudges.AnySound);
        var finished = new TaskCompletionSource<TranscriptionOutcome>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        engine.TranscriptionFinished += result => finished.TrySetResult(result);

        Assert.Equal(1, engine.EnqueueFileTranscriptions([wav]));
        TranscriptionOutcome outcome = await finished.Task.WaitAsync(
            TimeSpan.FromSeconds(10), testCancellation);

        Assert.Equal(TranscriptionOutcome.SavedToFile, outcome);
        Assert.True(backend.CallCount > 0);
        Assert.False(store.Exists);
        Assert.False(store.AttemptedExists);
    }

    [Theory]
    [InlineData(TakeOutcomes.ClipboardOnly, TakeEndReasons.Delivered, true)]
    [InlineData(TakeOutcomes.None, TakeEndReasons.NoText, true)]
    [InlineData(TakeOutcomes.None, TakeEndReasons.EmptyAudio, true)]
    [InlineData(TakeOutcomes.None, TakeEndReasons.StateLost, false)]
    [InlineData(TakeOutcomes.None, TakeEndReasons.Cancelled, false)]
    [InlineData(TakeOutcomes.Failed, TakeEndReasons.MicrophoneError, false)]
    [InlineData(TakeOutcomes.Failed, TakeEndReasons.TranscriptionUnavailable, false)]
    [InlineData(TakeOutcomes.Failed, TakeEndReasons.ModelNotLoaded, false)]
    [InlineData(TakeOutcomes.Failed, TakeEndReasons.CopyFailed, false)]
    [InlineData(TakeOutcomes.Failed, TakeEndReasons.PipelineCrashed, false)]
    [InlineData(TakeOutcomes.Abandoned, TakeEndReasons.WorkerExit, false)]
    public void TheAudioGoesOnlyWhenNothingIsLeftToRecover(string outcome, string reason, bool discarded)
    {
        Assert.Equal(discarded, TranscriptionEngine.DiscardsTakeAudio(outcome, reason));
    }

    [Fact]
    [Trait("Category", "regression")]
    public void NoFailureReasonEverDiscardsTheAudio()
    {
        string[] reasons = typeof(TakeEndReasons)
            .GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .Where(field => field.IsLiteral)
            .Select(field => (string)field.GetRawConstantValue()!)
            .ToArray();
        Assert.NotEmpty(reasons);

        foreach (string reason in reasons.Where(TranscriptionEngine.IsFailureReason))
        {
            string outcome = TranscriptionEngine.TakeOutcomeName(TranscriptionOutcome.None, reason);

            Assert.Equal(TakeOutcomes.Failed, outcome);
            Assert.False(
                TranscriptionEngine.DiscardsTakeAudio(outcome, reason),
                $"The audio would be deleted after the failure '{reason}'.");
        }
    }

    private static async Task<TranscriptionOutcome> RunTakeAsync(
        TranscriptionEngine engine, Task? calls, CancellationToken testCancellation)
    {
        var finished = new TaskCompletionSource<TranscriptionOutcome>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        engine.StatusChanged += status =>
        {
            if (status == Loc.Get("Status_Ready")) ready.TrySetResult();
        };
        engine.TranscriptionFinished += result => finished.TrySetResult(result);

        Assert.Equal(ToggleResult.Started, engine.RequestToggle());
        if (calls is not null)
            await calls.WaitAsync(TimeSpan.FromSeconds(5), testCancellation);
        Assert.Equal(ToggleResult.Stopped, engine.RequestToggle());

        TranscriptionOutcome outcome = await finished.Task.WaitAsync(
            TimeSpan.FromSeconds(10), testCancellation);
        await ready.Task.WaitAsync(TimeSpan.FromSeconds(5), testCancellation);
        return outcome;
    }

    private static void WriteToneWav(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        const int rate = 16_000;
        int samples = rate * 3 / 2;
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
        {
            double tone = i < rate ? Math.Sin(2 * Math.PI * 440 * i / rate) * 0.5 : 0;
            writer.Write((short)(tone * short.MaxValue));
        }
    }
}
