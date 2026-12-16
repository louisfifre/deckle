using System.Collections.Concurrent;
using System.Diagnostics.Tracing;
using Deckle.Audio;
using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Diagnostics.Telemetry;
using Deckle.TestSupport;
using Deckle.Llm;
using Deckle.Llm.Rewrite;
using Deckle.Transcription;
using Xunit;
using Deckle.Localization;

namespace Deckle.Transcription.Tests;

[Collection(OperationalObservabilityCollection.Name)]
[Trait("Category", "integration")]
public sealed class LiveTranscriptionPipelineTests
{
    [Fact]
    public async Task TwoLiveUtterancesAreConsumedSequentiallyAndDeliveredOnce()
    {
        CancellationToken testCancellation = TestContext.Current.CancellationToken;
        var capture = new ScriptedMicrophoneCapture(utteranceCount: 2);
        var backend = new SequencedBackend([TestInference, "bonjour", "Deckle"]);
        var clipboard = new RecordingClipboardWriter();
        using var engine = new TranscriptionEngine(
            new StreamingHost(),
            backend,
            capture,
            clipboard,
            voiceJudges: TestVoiceJudges.AnySound);
        var statuses = new ConcurrentQueue<string>();
        var segments = new ConcurrentQueue<string>();
        var snapshots = new ConcurrentQueue<TranscriptSnapshot>();
        var finished = new TaskCompletionSource<TranscriptionOutcome>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var ready = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);
        int finishCount = 0;

        engine.StatusChanged += status =>
        {
            statuses.Enqueue(status);
            if (status == Loc.Get("Status_Ready"))
                ready.TrySetResult();
        };
        engine.NewSegment += segment => segments.Enqueue(segment.Text);
        engine.TranscriptChanged += snapshots.Enqueue;
        engine.TranscriptionFinished += outcome =>
        {
            Interlocked.Increment(ref finishCount);
            finished.TrySetResult(outcome);
        };

        Assert.Equal(
            ToggleResult.Started,
            engine.RequestToggle());
        await backend.AllCallsCompleted.Task.WaitAsync(
            TimeSpan.FromSeconds(5), testCancellation);

        Assert.True(engine.IsRecording);
        Assert.Equal(
            ToggleResult.Stopped,
            engine.RequestToggle());

        Assert.Equal(
            TranscriptionOutcome.ClipboardOnly,
            await finished.Task.WaitAsync(TimeSpan.FromSeconds(5), testCancellation));
        await ready.Task.WaitAsync(TimeSpan.FromSeconds(5), testCancellation);

        Assert.Equal(
            [
                Loc.Get("Status_Recording"),
                Loc.Get("Status_Transcribing"),
                Loc.Get("Status_Ready"),
            ],
            statuses.ToArray());
        Assert.Equal(1, Volatile.Read(ref finishCount));
        Assert.Equal(1, clipboard.WriteCount);
        Assert.Equal("bonjour\n\nDeckle", clipboard.Text);
        Assert.Equal(["bonjour", "Deckle"], segments.ToArray());
        Assert.Equal(
            [
                new TranscriptSnapshot("bonjour", TranscriptChangeKind.Appended),
                new TranscriptSnapshot("bonjour\n\nDeckle", TranscriptChangeKind.Appended),
            ],
            snapshots.ToArray());
        Assert.Equal(3, backend.CallCount);
        Assert.Equal(1, backend.MaxConcurrentCalls);
        Assert.All(backend.SampleCounts.Skip(1), count =>
            Assert.Equal(ScriptedMicrophoneCapture.UtteranceSamples + TrailingNoisePad.PadSamples, count));
        Assert.Equal("", backend.Contexts[1].PrimingText);
        Assert.Equal("bonjour", backend.Contexts[2].PrimingText);
        Assert.False(engine.IsBusy);
    }

    [Fact]
    [Trait("Category", "observability")]
    public async Task AMicrophoneThatCannotOpenIsAUserIncidentUntilTheNextCaptureStarts()
    {
        CancellationToken testCancellation = TestContext.Current.CancellationToken;
        UserIncidentRegistry.Instance.Close(UserIncidents.Microphone);
        var capture = new ScriptedMicrophoneCapture(utteranceCount: 2) { ProbeFails = true };
        var backend = new SequencedBackend([TestInference, "bonjour", "Deckle"]);
        using var engine = new TranscriptionEngine(
            new StreamingHost(),
            backend,
            capture,
            new RecordingClipboardWriter(),
            voiceJudges: TestVoiceJudges.AnySound);

        Assert.Equal(ToggleResult.IgnoredBusy, engine.RequestToggle());

        UserIncident incident = Assert.Single(
            UserIncidentRegistry.Instance.Snapshot(), i => i.Id == UserIncidents.Microphone);
        Assert.Equal("probe", incident.Reason);

        capture.ProbeFails = false;
        await RunOneTakeAsync(engine, backend, testCancellation);

        Assert.False(UserIncidentRegistry.Instance.IsOpen(UserIncidents.Microphone));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Category", "regression")]
    public async Task TheFirstUtteranceAfterTheWarmUpDoesNotContinueTheWarmUpCall(bool modelLoaded)
    {
        CancellationToken testCancellation = TestContext.Current.CancellationToken;
        var capture = new ScriptedMicrophoneCapture(utteranceCount: 2);
        var backend = new SequencedBackend(
            ["Sous-titrage Société Radio-Canada", "bonjour", "Deckle"],
            modelLoaded);
        using var engine = new TranscriptionEngine(
            new StreamingHost(),
            backend,
            capture,
            new RecordingClipboardWriter(),
            voiceJudges: TestVoiceJudges.AnySound);
        var finished = new TaskCompletionSource<TranscriptionOutcome>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        engine.TranscriptionFinished += outcome => finished.TrySetResult(outcome);

        Assert.Equal(
            ToggleResult.Started,
            engine.RequestToggle());
        await backend.AllCallsCompleted.Task.WaitAsync(
            TimeSpan.FromSeconds(5), testCancellation);
        engine.RequestToggle();
        await finished.Task.WaitAsync(TimeSpan.FromSeconds(5), testCancellation);

        IReadOnlyList<TranscriptionContext> contexts = backend.Contexts;
        Assert.Equal(3, contexts.Count);
        Assert.False(contexts[0].EmitPreamble);
        Assert.False(contexts[0].ContinuesPreviousCall);
        Assert.False(contexts[1].ContinuesPreviousCall);
        Assert.True(contexts[2].ContinuesPreviousCall);
    }

    [Fact]
    [Trait("Category", "regression")]
    public async Task CaptureStopsAtTheStopPress()
    {
        CancellationToken testCancellation = TestContext.Current.CancellationToken;
        var capture = new ScriptedMicrophoneCapture(utteranceCount: 2);
        var backend = new SequencedBackend([TestInference, "bonjour", "Deckle"]);
        using var engine = new TranscriptionEngine(
            new StreamingHost(),
            backend,
            capture,
            new RecordingClipboardWriter(),
            voiceJudges: TestVoiceJudges.AnySound);
        var finished = new TaskCompletionSource<TranscriptionOutcome>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        engine.TranscriptionFinished += outcome => finished.TrySetResult(outcome);

        Assert.Equal(ToggleResult.Started, engine.RequestToggle());
        await backend.AllCallsCompleted.Task.WaitAsync(
            TimeSpan.FromSeconds(5), testCancellation);

        Assert.Equal(ToggleResult.Stopped, engine.RequestToggle());

        Assert.True(capture.RecordToken.IsCancellationRequested);
        Assert.Equal(ToggleResult.IgnoredBusy, engine.RequestToggle());

        await finished.Task.WaitAsync(TimeSpan.FromSeconds(5), testCancellation);
    }

    [Fact]
    [Trait("Category", "regression")]
    public async Task APhantomUtteranceIsLeftOutOfTheDeliveredText()
    {
        CancellationToken testCancellation = TestContext.Current.CancellationToken;
        var backend = new SequencedBackend(
            [TestInference, "bonjour", "phantom"],
            segments:
            [
                new TranscriptionSegment(TestInference, 0, 10, 1f, 0f),
                new TranscriptionSegment("bonjour", 0, 30, 0.9f, 0f, 2, 0.8f),
                new TranscriptionSegment("phantom", 0, 30, 0.601f, 0f, 12, 0.079f),
            ]);
        var clipboard = new RecordingClipboardWriter();
        using var engine = new TranscriptionEngine(
            new StreamingHost(),
            backend,
            new ScriptedMicrophoneCapture(utteranceCount: 2, voiceMs: 400),
            clipboard,
            voiceJudges: TestVoiceJudges.AnySound);

        await RunOneTakeAsync(engine, backend, testCancellation);

        Assert.Equal("bonjour", clipboard.Text);
    }

    [Fact]
    [Trait("Category", "regression")]
    public async Task EveryUtteranceReachesTheBackendWithANoiseTailAfterItsSpeech()
    {
        CancellationToken testCancellation = TestContext.Current.CancellationToken;
        var backend = new SequencedBackend([TestInference, "bonjour", "Deckle"]);
        using var engine = new TranscriptionEngine(
            new StreamingHost(),
            backend,
            new ScriptedMicrophoneCapture(utteranceCount: 2),
            new RecordingClipboardWriter(),
            voiceJudges: TestVoiceJudges.AnySound);

        await RunOneTakeAsync(engine, backend, testCancellation);

        Assert.All(backend.ReceivedSamples.Skip(1), received =>
        {
            float[] tail = received[^TrailingNoisePad.PadSamples..];
            Assert.Contains(tail, sample => sample != 0f);
            var (rmsDbfs, _) = SampleLevels.Measure(tail);
            Assert.InRange(rmsDbfs, TrailingNoisePad.TargetRmsDbfs - 1, TrailingNoisePad.TargetRmsDbfs + 1);
        });
    }

    [Fact]
    public async Task EachTranscribedUtteranceIsPublishedInOrderWithItsText()
    {
        CancellationToken testCancellation = TestContext.Current.CancellationToken;
        var capture = new ScriptedMicrophoneCapture(utteranceCount: 2);
        var backend = new SequencedBackend([TestInference, "bonjour", "Deckle"]);
        var clipboard = new RecordingClipboardWriter();
        using var engine = new TranscriptionEngine(
            new StreamingHost(),
            backend,
            capture,
            clipboard,
            voiceJudges: TestVoiceJudges.AnySound);
        var utterances = new ConcurrentQueue<TranscribedUtterance>();
        var finished = new TaskCompletionSource<TranscriptionOutcome>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var ready = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);

        engine.UtteranceTranscribed += utterances.Enqueue;
        engine.StatusChanged += status =>
        {
            if (status == Loc.Get("Status_Ready"))
                ready.TrySetResult();
        };
        engine.TranscriptionFinished += outcome => finished.TrySetResult(outcome);

        Assert.Equal(
            ToggleResult.Started,
            engine.RequestToggle());
        await backend.AllCallsCompleted.Task.WaitAsync(
            TimeSpan.FromSeconds(5), testCancellation);
        Assert.Equal(
            ToggleResult.Stopped,
            engine.RequestToggle());

        await finished.Task.WaitAsync(TimeSpan.FromSeconds(5), testCancellation);
        await ready.Task.WaitAsync(TimeSpan.FromSeconds(5), testCancellation);

        TranscribedUtterance[] published = utterances.ToArray();
        Assert.Equal(2, published.Length);
        Assert.Equal(0, published[0].Index);
        Assert.Equal("bonjour", published[0].Text);
        Assert.False(published[0].StartsParagraph);
        Assert.Equal(1, published[1].Index);
        Assert.Equal("Deckle", published[1].Text);
        Assert.True(published[1].StartsParagraph);
    }

    [Fact]
    public async Task RecoveryFileHoldsTheRawTextDuringTheTakeAndIsGoneOnceDelivered()
    {
        CancellationToken testCancellation = TestContext.Current.CancellationToken;
        string root = Path.Combine(AppContext.BaseDirectory, $"live-recovery-{Guid.NewGuid():N}");
        try
        {
            var store = new DictationRecoveryStore(Path.Combine(root, "dictation.dat"));
            var capture = new ScriptedMicrophoneCapture(utteranceCount: 2);
            var backend = new SequencedBackend([TestInference, "bonjour", "Deckle"]);
            using var engine = new TranscriptionEngine(
                new StreamingHost(),
                backend,
                capture,
                new RecordingClipboardWriter(),
                recovery: store,
                voiceJudges: TestVoiceJudges.AnySound);
            var finished = new TaskCompletionSource<TranscriptionOutcome>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            engine.StatusChanged += status =>
            {
                if (status == Loc.Get("Status_Ready")) ready.TrySetResult();
            };
            engine.TranscriptionFinished += outcome => finished.TrySetResult(outcome);

            Assert.Equal(ToggleResult.Started, engine.RequestToggle());
            await backend.AllCallsCompleted.Task.WaitAsync(
                TimeSpan.FromSeconds(5), testCancellation);

            string text = string.Empty;
            for (int i = 0; i < 100 && text != "bonjour\n\nDeckle"; i++)
            {
                store.TryRead(out text);
                if (text != "bonjour\n\nDeckle")
                    await Task.Delay(50, testCancellation);
            }
            Assert.Equal("bonjour\n\nDeckle", text);

            Assert.Equal(ToggleResult.Stopped, engine.RequestToggle());
            await finished.Task.WaitAsync(TimeSpan.FromSeconds(5), testCancellation);
            await ready.Task.WaitAsync(TimeSpan.FromSeconds(5), testCancellation);

            Assert.False(store.Exists);
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    [Trait("Category", "regression")]
    public async Task RecoveryFileSurvivesAMicrophoneErrorAfterTranscribedUtterances()
    {
        CancellationToken testCancellation = TestContext.Current.CancellationToken;
        string root = Path.Combine(AppContext.BaseDirectory, $"live-recovery-{Guid.NewGuid():N}");
        try
        {
            var store = new DictationRecoveryStore(Path.Combine(root, "dictation.dat"));
            var clipboard = new RecordingClipboardWriter();
            using var engine = new TranscriptionEngine(
                new StreamingHost(),
                new SequencedBackend([TestInference, "bonjour", "Deckle"]),
                new ScriptedMicrophoneCapture(utteranceCount: 2, CaptureOutcome.MicError),
                clipboard,
                recovery: store,
                voiceJudges: TestVoiceJudges.AnySound);

            await RunTakeToIdleAsync(engine, store, "bonjour\n\nDeckle", testCancellation);

            Assert.Equal(0, clipboard.WriteCount);
            Assert.Equal(DictationRecoveryReadStatus.Restored, store.TryRead(out string kept));
            Assert.Equal("bonjour\n\nDeckle", kept);
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    [Trait("Category", "regression")]
    public async Task RecoveryFileIsGoneWhenTheRewriteFailsAfterTheRawCopy()
    {
        CancellationToken testCancellation = TestContext.Current.CancellationToken;
        string root = Path.Combine(AppContext.BaseDirectory, $"live-recovery-{Guid.NewGuid():N}");
        try
        {
            var store = new DictationRecoveryStore(Path.Combine(root, "dictation.dat"));
            var clipboard = new RecordingClipboardWriter();
            var rewrite = new ThrowingRewriteService();
            using var engine = new TranscriptionEngine(
                RewritingHost(batchRewriting: false),
                new SequencedBackend([TestInference, "bonjour", "Deckle"]),
                new ScriptedMicrophoneCapture(utteranceCount: 2),
                clipboard,
                rewrite,
                recovery: store,
                voiceJudges: TestVoiceJudges.AnySound);

            await RunTakeToIdleAsync(engine, store, "bonjour\n\nDeckle", testCancellation);

            Assert.Equal(1, rewrite.Calls);
            Assert.Equal("bonjour\n\nDeckle", clipboard.Text);
            Assert.False(store.Exists);
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    private static async Task RunTakeToIdleAsync(
        TranscriptionEngine engine,
        DictationRecoveryStore store,
        string expectedText,
        CancellationToken testCancellation)
    {
        int stopped = 0;
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        engine.TranscriptionFinished += _ => finished.TrySetResult();
        engine.StatusChanged += status =>
        {
            if (Volatile.Read(ref stopped) == 1 && status == Loc.Get("Status_Ready"))
                ready.TrySetResult();
        };

        Assert.Equal(ToggleResult.Started, engine.RequestToggle());

        string text = string.Empty;
        for (int i = 0; i < 100 && text != expectedText; i++)
        {
            store.TryRead(out text);
            if (text != expectedText)
                await Task.Delay(50, testCancellation);
        }
        Assert.Equal(expectedText, text);

        Volatile.Write(ref stopped, 1);
        Assert.Equal(ToggleResult.Stopped, engine.RequestToggle());
        await finished.Task.WaitAsync(TimeSpan.FromSeconds(5), testCancellation);
        await ready.Task.WaitAsync(TimeSpan.FromSeconds(5), testCancellation);
    }
    private static readonly string FirstLongUtterance = string.Concat(
        Enumerable.Repeat("Je commence par le premier sujet de cette dictée. ", 5)).Trim();
    private static readonly string SecondLongUtterance = string.Concat(
        Enumerable.Repeat("Puis je passe au second sujet, qui est différent. ", 5)).Trim();

    [Fact]
    public async Task BatchRewritingRewritesEachBatchAndDeliversTheirJoinedRewrites()
    {
        CancellationToken testCancellation = TestContext.Current.CancellationToken;
        var capture = new ScriptedMicrophoneCapture(utteranceCount: 2);
        var backend = new SequencedBackend([TestInference, FirstLongUtterance, SecondLongUtterance]);
        var clipboard = new RecordingClipboardWriter();
        var rewrite = new BracketingRewriteService();
        using var engine = new TranscriptionEngine(
            RewritingHost(batchRewriting: true),
            backend,
            capture,
            clipboard,
            rewrite,
            voiceJudges: TestVoiceJudges.AnySound);

        await RunOneTakeAsync(engine, backend, testCancellation);

        Assert.Equal(
            new[] { FirstLongUtterance, SecondLongUtterance }.Order(),
            rewrite.Inputs.Order());
        Assert.InRange(clipboard.WriteCount, 1, 2);
        Assert.Equal(
            "[" + FirstLongUtterance + "]\n\n[" + SecondLongUtterance + "]",
            clipboard.Text);
    }

    [Fact]
    public async Task WithBatchRewritingOffTheWholeTakeIsRewrittenOnce()
    {
        CancellationToken testCancellation = TestContext.Current.CancellationToken;
        var capture = new ScriptedMicrophoneCapture(utteranceCount: 2);
        var backend = new SequencedBackend([TestInference, FirstLongUtterance, SecondLongUtterance]);
        var clipboard = new RecordingClipboardWriter();
        var rewrite = new BracketingRewriteService();
        using var engine = new TranscriptionEngine(
            RewritingHost(batchRewriting: false),
            backend,
            capture,
            clipboard,
            rewrite,
            voiceJudges: TestVoiceJudges.AnySound);

        await RunOneTakeAsync(engine, backend, testCancellation);

        string rawTake = FirstLongUtterance + "\n\n" + SecondLongUtterance;
        Assert.Equal([rawTake], rewrite.Inputs);
        Assert.Equal(2, clipboard.WriteCount);
        Assert.Equal("[" + rawTake + "]", clipboard.Text);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(1_000_000, false)]
    public async Task TheFirstStepsLengthChoosesWhetherAStreamedTakeIsRewritten(int fromChars, bool rewritten)
    {
        CancellationToken testCancellation = TestContext.Current.CancellationToken;
        var capture = new ScriptedMicrophoneCapture(utteranceCount: 2);
        var backend = new SequencedBackend([TestInference, FirstLongUtterance, SecondLongUtterance]);
        var clipboard = new RecordingClipboardWriter();
        var rewrite = new BracketingRewriteService();
        StreamingHost host = RewritingHost(batchRewriting: false);
        RewriteProfile byLength = host.Llm.Profiles[1];
        byLength.Id = "by-length";
        host.Llm.Dictation.Steps = [new RewriteStep { FromChars = fromChars, ProfileId = "by-length" }];
        using var engine = new TranscriptionEngine(host, backend, capture, clipboard, rewrite, voiceJudges: TestVoiceJudges.AnySound);

        await RunOneTakeAsync(engine, backend, testCancellation);

        Assert.Equal(rewritten ? ["by-length"] : [], rewrite.ProfileIds);
        Assert.Equal(rewritten ? 2 : 1, clipboard.WriteCount);
    }

    [Fact]
    public async Task AProfileShortcutRewritesTheTakeWithThatProfile()
    {
        CancellationToken testCancellation = TestContext.Current.CancellationToken;
        var capture = new ScriptedMicrophoneCapture(utteranceCount: 2);
        var backend = new SequencedBackend([TestInference, FirstLongUtterance, SecondLongUtterance]);
        var clipboard = new RecordingClipboardWriter();
        var rewrite = new BracketingRewriteService();
        StreamingHost host = RewritingHost(batchRewriting: false);
        host.Llm.Dictation.Enabled = false;
        host.Llm.Profiles[1].Id = "shortcut";
        using var engine = new TranscriptionEngine(host, backend, capture, clipboard, rewrite, voiceJudges: TestVoiceJudges.AnySound);

        await RunOneTakeAsync(engine, backend, testCancellation, rewriteProfileId: "shortcut");

        Assert.Equal(["shortcut"], rewrite.ProfileIds);
    }

    [Fact]
    [Trait("Category", "observability")]
    public async Task ADeliveredTakeWritesOneMilestoneStartAndOneEndSharingTheirWorkId()
    {
        CancellationToken testCancellation = TestContext.Current.CancellationToken;
        using var listener = new TestEventListener("Deckle-Whisp");
        var backend = new SequencedBackend([TestInference, "bonjour", "Deckle"]);
        using var engine = new TranscriptionEngine(
            new StreamingHost(),
            backend,
            new ScriptedMicrophoneCapture(utteranceCount: 2),
            new RecordingClipboardWriter(),
            voiceJudges: TestVoiceJudges.AnySound);

        await RunOneTakeAsync(engine, backend, testCancellation);

        EventWrittenEventArgs started = Assert.Single(
            listener.Events, e => e.EventName == nameof(DeckleWhispSource.TakeStarted));
        EventWrittenEventArgs ended = Assert.Single(
            listener.Events, e => e.EventName == nameof(DeckleWhispSource.TakeEnded));
        Assert.Equal(PayloadOf(started, "work_id"), PayloadOf(ended, "work_id"));
        Assert.StartsWith("w", (string)PayloadOf(started, "work_id")!);
        Assert.Equal(TakeKinds.Dictation, PayloadOf(started, "kind"));
        Assert.False(string.IsNullOrEmpty((string?)PayloadOf(started, "transcription_id")));
        Assert.Equal(TakeOutcomes.ClipboardOnly, PayloadOf(ended, "outcome"));
        Assert.Equal(TakeEndReasons.Delivered, PayloadOf(ended, "reason"));
    }

    [Fact]
    [Trait("Category", "observability")]
    public async Task ATakeWithoutSpeechEndsInTheLogAsNoneBecauseOfNoText()
    {
        CancellationToken testCancellation = TestContext.Current.CancellationToken;
        using var listener = new TestEventListener("Deckle-Whisp");
        var clipboard = new RecordingClipboardWriter();
        using var engine = new TranscriptionEngine(
            new StreamingHost(),
            new SequencedBackend([TestInference]),
            new ScriptedMicrophoneCapture(utteranceCount: 0),
            clipboard,
            voiceJudges: TestVoiceJudges.AnySound);
        var finished = new TaskCompletionSource<TranscriptionOutcome>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var ready = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);
        engine.StatusChanged += status =>
        {
            if (status == Loc.Get("Status_Ready"))
                ready.TrySetResult();
        };
        engine.TranscriptionFinished += outcome => finished.TrySetResult(outcome);

        Assert.Equal(ToggleResult.Started, engine.RequestToggle());
        Assert.Equal(ToggleResult.Stopped, engine.RequestToggle());
        Assert.Equal(
            TranscriptionOutcome.None,
            await finished.Task.WaitAsync(TimeSpan.FromSeconds(5), testCancellation));
        await ready.Task.WaitAsync(TimeSpan.FromSeconds(5), testCancellation);

        EventWrittenEventArgs started = Assert.Single(
            listener.Events, e => e.EventName == nameof(DeckleWhispSource.TakeStarted));
        EventWrittenEventArgs ended = Assert.Single(
            listener.Events, e => e.EventName == nameof(DeckleWhispSource.TakeEnded));
        Assert.Equal(PayloadOf(started, "work_id"), PayloadOf(ended, "work_id"));
        Assert.Equal(TakeOutcomes.None, PayloadOf(ended, "outcome"));
        Assert.Equal(TakeEndReasons.NoText, PayloadOf(ended, "reason"));
        Assert.Equal(0, clipboard.WriteCount);
    }

    [Fact]
    [Trait("Category", "regression")]
    public async Task ARefusedClipboardCopyIsAnnouncedAndTheRecoveryFileKeepsTheDictation()
    {
        CancellationToken testCancellation = TestContext.Current.CancellationToken;
        string root = Path.Combine(AppContext.BaseDirectory, $"live-recovery-{Guid.NewGuid():N}");
        try
        {
            using var listener = new TestEventListener("Deckle-Whisp");
            var store = new DictationRecoveryStore(Path.Combine(root, "dictation.dat"));
            var clipboard = new RecordingClipboardWriter { Status = ClipboardWriteStatus.SetDataFailed };
            using var engine = new TranscriptionEngine(
                new StreamingHost(),
                new SequencedBackend([TestInference, "bonjour", "Deckle"]),
                new ScriptedMicrophoneCapture(utteranceCount: 2),
                clipboard,
                recovery: store,
                voiceJudges: TestVoiceJudges.AnySound);
            var outcomes = new ConcurrentQueue<TranscriptionOutcome>();
            engine.TranscriptionFinished += outcomes.Enqueue;

            await RunTakeToIdleAsync(engine, store, "bonjour\n\nDeckle", testCancellation);

            Assert.Equal([TranscriptionOutcome.None], outcomes.ToArray());
            Assert.Equal(1, clipboard.WriteCount);
            EventWrittenEventArgs told = Assert.Single(
                listener.Events,
                e => e.EventName == nameof(DeckleWhispSource.UserFeedbackEmitted)
                    && (string?)PayloadOf(e, "title") == Loc.Get("Engine_ClipboardCopyFailed_Refused_Title"));
            Assert.Equal(Loc.Get("Engine_ClipboardCopyFailed_Refused_Body"), PayloadOf(told, "body"));
            Assert.Equal(DictationRecoveryReadStatus.Restored, store.TryRead(out string kept));
            Assert.Equal("bonjour\n\nDeckle", kept);
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    [Trait("Category", "regression")]
    public async Task AQuietMicrophoneWarnsOnceAndTheTakeStillDelivers()
    {
        CancellationToken testCancellation = TestContext.Current.CancellationToken;
        using var listener = new TestEventListener("Deckle-Whisp");
        var backend = new SequencedBackend([TestInference, "bonjour", "Deckle"]);
        var clipboard = new RecordingClipboardWriter();
        using var engine = new TranscriptionEngine(
            new StreamingHost(),
            backend,
            new ScriptedMicrophoneCapture(utteranceCount: 2, lowAudioAfterStart: true),
            clipboard,
            voiceJudges: TestVoiceJudges.AnySound);

        await RunOneTakeAsync(engine, backend, testCancellation);

        EventWrittenEventArgs warning = Assert.Single(
            listener.Events,
            e => e.EventName == nameof(DeckleWhispSource.UserFeedbackEmitted)
                && (string?)PayloadOf(e, "title") == Loc.Get("Engine_LowAudio_Title"));
        Assert.Equal(Loc.Get("Engine_LowAudio_Body"), PayloadOf(warning, "body"));
        Assert.Equal("bonjour\n\nDeckle", clipboard.Text);
    }

    [Fact]
    [Trait("Category", "observability")]
    public void TheTakeAndFileBatchEventsTravelInTheLog()
    {
        string[] lifecycle =
        [
            nameof(DeckleWhispSource.TakeStarted),
            nameof(DeckleWhispSource.TakeEnded),
            nameof(DeckleWhispSource.FileTranscriptionBatchStarted),
            nameof(DeckleWhispSource.FileTranscriptionBatchCompleted),
            nameof(DeckleWhispSource.FileTranscriptionBatchAborted),
        ];

        string[] outsideTheLog = ProviderManifest.EventsOf(typeof(DeckleWhispSource))
            .Where(declared => lifecycle.Contains(declared.Name)
                && !ObservationTags.IsMilestone(declared.Tags))
            .Select(declared => declared.Name)
            .ToArray();

        Assert.Empty(outsideTheLog);
    }

    private static object? PayloadOf(EventWrittenEventArgs e, string name) =>
        e.Payload![e.PayloadNames!.IndexOf(name)];
    internal static async Task RunOneTakeAsync(
        TranscriptionEngine engine, SequencedBackend backend, CancellationToken testCancellation,
        string? rewriteProfileId = null)
    {
        var finished = new TaskCompletionSource<TranscriptionOutcome>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var ready = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);
        engine.StatusChanged += status =>
        {
            if (status == Loc.Get("Status_Ready"))
                ready.TrySetResult();
        };
        engine.TranscriptionFinished += outcome => finished.TrySetResult(outcome);

        Assert.Equal(
            ToggleResult.Started,
            engine.RequestToggle(rewriteProfileId));
        await backend.AllCallsCompleted.Task.WaitAsync(
            TimeSpan.FromSeconds(5), testCancellation);
        Assert.Equal(
            ToggleResult.Stopped,
            engine.RequestToggle());

        Assert.Equal(
            TranscriptionOutcome.ClipboardOnly,
            await finished.Task.WaitAsync(TimeSpan.FromSeconds(5), testCancellation));
        await ready.Task.WaitAsync(TimeSpan.FromSeconds(5), testCancellation);
    }

    internal static StreamingHost RewritingHost(bool batchRewriting)
    {
        var host = new StreamingHost();
        LlmSettings llm = host.Llm;
        RewriteProfile profile = llm.Profiles[0];
        profile.Id = "test-profile";
        llm.Dictation = new DictationRewriteSettings
        {
            Enabled = true,
            RewriteWhileSpeaking = batchRewriting,
            Steps = [new RewriteStep { ProfileId = profile.Id, BlockChars = DictationRewriteSettings.MinBlockChars }],
        };
        return host;
    }

    private sealed class BracketingRewriteService : IRewriteService
    {
        private readonly ConcurrentQueue<string> _inputs = new();
        private readonly ConcurrentQueue<string> _profileIds = new();

        public string[] Inputs => _inputs.ToArray();
        public string[] ProfileIds => _profileIds.ToArray();

        public GenerationResult Rewrite(string text, RewriteProfile profile)
        {
            _inputs.Enqueue(text);
            _profileIds.Enqueue(profile.Id);
            return new GenerationResult("[" + text + "]", 1, 0, 0, 0, 0, 0);
        }

        public GenerationResult RewriteParagraph(string paragraph, CancellationToken cancellationToken) => default;
    }

    private sealed class ThrowingRewriteService : IRewriteService
    {
        private int _calls;

        public int Calls => Volatile.Read(ref _calls);

        public GenerationResult Rewrite(string text, RewriteProfile profile)
        {
            Interlocked.Increment(ref _calls);
            throw new InvalidOperationException("rewrite failed");
        }

        public GenerationResult RewriteParagraph(string paragraph, CancellationToken cancellationToken) => default;
    }

    internal sealed class StreamingHost : ITranscriptionEngineHost
    {
        public StreamingHost()
        {
            Transcription.Streaming.Strategy = PipelineStrategyKind.Streaming;
            Transcription.Streaming.Segmenter.CutSilenceMs = SegmenterSettings.MinCutSilenceMs;
        }

        public TranscriptionSettings Transcription { get; } = new();
        public CaptureSettings Audio { get; } = new();
        public TelemetrySettings Telemetry { get; } = new();
        public LlmSettings Llm { get; } = new()
        {
            Profiles =
            [
                new RewriteProfile { Id = "light", Name = "Light" },
                new RewriteProfile { Id = "structured", Name = "Structured" },
            ],
        };
        public string ResolveModelsDirectory() => Path.GetTempPath();
    }

    internal sealed class ScriptedMicrophoneCapture : IMicrophoneCapture
    {
        private const int FrameSamples = 800;

        internal const int UtteranceSamples = 512 + 16 * FrameSamples + SpeechSegmenter.CutMarginMs * 16;

        internal static int TakeSamples(int utteranceCount)
            => utteranceCount == 0 ? 0 : (utteranceCount * (5_600 + 800) + 5_600) * 16;

        internal static float[] TakeAudio(int utteranceCount)
        {
            var audio = new List<float>();
            for (int utterance = 0; utterance < utteranceCount; utterance++)
            {
                audio.AddRange(new float[5_600 * 16]);
                audio.AddRange(Enumerable.Repeat(0.1f, 800 * 16));
            }
            if (utteranceCount > 0)
                audio.AddRange(new float[5_600 * 16]);
            return audio.ToArray();
        }

        private readonly int _utteranceCount;
        private readonly CaptureOutcome _outcome;
        private readonly bool _lowAudioAfterStart;
        private readonly int _pauseFrames;
        private readonly int _voiceFrames;

        public ScriptedMicrophoneCapture(
            int utteranceCount,
            CaptureOutcome outcome = CaptureOutcome.Completed,
            bool lowAudioAfterStart = false,
            int pauseMs = 5_600,
            int voiceMs = 800)
        {
            _utteranceCount = utteranceCount;
            _outcome = outcome;
            _lowAudioAfterStart = lowAudioAfterStart;
            _pauseFrames = pauseMs / 50;
            _voiceFrames = voiceMs / 50;
        }

        public event Action<float>? AudioLevel { add { } remove { } }
        public event Action<CaptureFrame>? Frame;
        public event Action? CaptureStarted;
        public event Action? LowAudioDetected;

        public CancellationToken RecordToken { get; private set; }
        public long StopObservedTimestamp { get; private set; }

        public TaskCompletionSource StopObserved { get; } = new(
            TaskCreationOptions.RunContinuationsAsynchronously);
        public ManualResetEventSlim? HoldAfterStop { get; init; }

        public bool ProbeFails { get; set; }

        public ProbeResult Probe(string endpointId) => ProbeFails
            ? new(false, MicErrorKind.NotDetected, 2)
            : new(true, MicErrorKind.None, 0);

        public CaptureResult Record(
            IAudioRecordingHost host,
            CancellationToken cancellationToken)
        {
            RecordToken = cancellationToken;
            CaptureStarted?.Invoke();
            if (_lowAudioAfterStart)
                LowAudioDetected?.Invoke();
            var captured = new List<float>();
            void Emit(float level, int frames)
            {
                for (int frameIndex = 0; frameIndex < frames; frameIndex++)
                {
                    var samples = new float[FrameSamples];
                    Array.Fill(samples, level);
                    captured.AddRange(samples);
                    Frame?.Invoke(new CaptureFrame(samples, level));
                }
            }
            for (int utterance = 0; utterance < _utteranceCount; utterance++)
            {
                Emit(0f, _pauseFrames);
                Emit(0.1f, _voiceFrames);
            }
            if (_utteranceCount > 0)
                Emit(0f, _pauseFrames);

            if (!cancellationToken.WaitHandle.WaitOne(TimeSpan.FromSeconds(5)))
                throw new TimeoutException("The scripted live capture was not stopped.");
            StopObservedTimestamp = System.Diagnostics.Stopwatch.GetTimestamp();
            StopObserved.TrySetResult();
            if (HoldAfterStop is not null && !HoldAfterStop.Wait(TimeSpan.FromSeconds(5)))
                throw new TimeoutException("The held capture was never released.");

            return new CaptureResult(
                captured.ToArray(),
                _outcome,
                TimeSpan.Zero,
                ErrorCode: 0);
        }

        public void Dispose() { }
    }

    internal const string TestInference = "test inference";

    internal sealed class SequencedBackend : IAsrBackend
    {
        private readonly IReadOnlyList<string> _texts;
        private readonly object _gate = new();
        private readonly List<int> _sampleCounts = new();
        private readonly List<float[]> _lastSamples = new();
        private readonly List<TranscriptionContext> _contexts = new();
        private int _activeCalls;
        private int _callCount;
        private int _maxConcurrentCalls;
        private volatile bool _modelLoaded;

        public SequencedBackend(
            IReadOnlyList<string> texts,
            bool modelLoaded = true,
            IReadOnlyList<TranscriptionSegment>? segments = null,
            bool loadFails = false)
        {
            _texts = texts;
            _modelLoaded = modelLoaded;
            _scriptedSegments = segments;
            _loadFails = loadFails;
        }

        private readonly bool _loadFails;

        private readonly IReadOnlyList<TranscriptionSegment>? _scriptedSegments;

        public ManualResetEventSlim? HoldLoad { get; init; }
        public TaskCompletionSource LoadEntered { get; } = new(
            TaskCreationOptions.RunContinuationsAsynchronously);

        public string Name => "test";
        public bool IsModelLoaded => _modelLoaded;
        public string? DetectedAccelerator => "test";
        public int CallCount => Volatile.Read(ref _callCount);
        public int MaxConcurrentCalls => Volatile.Read(ref _maxConcurrentCalls);
        public IReadOnlyList<float[]> ReceivedSamples { get { lock (_gate) return _lastSamples.ToArray(); } }
        public IReadOnlyList<int> SampleCounts { get { lock (_gate) return _sampleCounts.ToArray(); } }
        public IReadOnlyList<TranscriptionContext> Contexts { get { lock (_gate) return _contexts.ToArray(); } }
        public TaskCompletionSource AllCallsCompleted { get; } = new(
            TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<ModelLoadResult> LoadModelAsync(CancellationToken ct)
        {
            LoadEntered.TrySetResult();
            if (HoldLoad is not null && !HoldLoad.Wait(TimeSpan.FromSeconds(5)))
                throw new TimeoutException("The held model load was never released.");

            if (_loadFails)
                return Task.FromResult(new ModelLoadResult(false, 0, null, "load_failed"));

            _modelLoaded = true;
            return Task.FromResult(new ModelLoadResult(true, 0, "test", null));
        }

        public void UnloadModel() { }

        public async Task<TranscriptionResult> TranscribeAsync(
            ReadOnlyMemory<float> pcmSamples,
            Action<TranscriptionSegment>? segmentSink,
            CancellationToken ct,
            TranscriptionContext? context = null)
        {
            int active = Interlocked.Increment(ref _activeCalls);
            lock (_gate)
                _maxConcurrentCalls = Math.Max(_maxConcurrentCalls, active);
            try
            {
                int callIndex = Interlocked.Increment(ref _callCount) - 1;
                string text = _texts[callIndex];
                lock (_gate)
                {
                    _sampleCounts.Add(pcmSamples.Length);
                    _lastSamples.Add(pcmSamples.ToArray());
                    _contexts.Add(context!);
                }

                await Task.Yield();
                var segment = _scriptedSegments is null
                    ? new TranscriptionSegment(text, 0, 10, 1f, 0f)
                    : _scriptedSegments[callIndex];
                segmentSink?.Invoke(segment);
                if (callIndex == _texts.Count - 1)
                    AllCallsCompleted.TrySetResult();
                return new TranscriptionResult([segment], text, 1, 0, false, 0);
            }
            finally
            {
                Interlocked.Decrement(ref _activeCalls);
            }
        }

        public void Dispose() { }
    }

    internal sealed class RecordingClipboardWriter : IClipboardWriter
    {
        private readonly ConcurrentQueue<string> _texts = new();
        private int _writeCount;

        public int WriteCount => Volatile.Read(ref _writeCount);
        public string? Text { get; private set; }

        public ClipboardWriteStatus Status { get; set; } = ClipboardWriteStatus.Success;

        public string[] Texts => _texts.ToArray();

        public ClipboardWriteResult TryWriteText(string text)
        {
            Text = text;
            _texts.Enqueue(text);
            Interlocked.Increment(ref _writeCount);
            return new ClipboardWriteResult(
                Status,
                text.Length,
                text.Length,
                (text.Length + 1) * 2,
                Handle: 1);
        }
    }

}
