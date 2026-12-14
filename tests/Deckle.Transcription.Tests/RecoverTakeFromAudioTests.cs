using System.Collections.Concurrent;
using System.Diagnostics.Tracing;
using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.TestSupport;
using Xunit;
using static Deckle.Transcription.Tests.LiveTranscriptionPipelineTests;
using Deckle.Localization;

namespace Deckle.Transcription.Tests;

// The engine entry point that transcribes the audio an interrupted take left
// on disk. The fakes are those of the live pipeline tests; the audio below has
// the same shape as the scripted capture's: per utterance, six voiced frames of
// 800 samples then one silent frame.
//
// In the observability collection because the engine writes Whisp events and
// the take-log tests listen to the provider process-wide.
[Collection(OperationalObservabilityCollection.Name)]
[Trait("Category", "integration")]
public sealed class RecoverTakeFromAudioTests : IDisposable
{
    private readonly string _root =
        Path.Combine(AppContext.BaseDirectory, $"recover-take-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    private static float[] Utterances(int count) => ScriptedMicrophoneCapture.TakeAudio(count);

    [Fact]
    public async Task TheRecoveredTextGoesToTheClipboardAndTheCallerAnnouncesIt()
    {
        var backend = new SequencedBackend([TestInference, "bonjour", "Deckle"]);
        var clipboard = new RecordingClipboardWriter();
        var takeAudio = new TakeAudioRecoveryStore(Path.Combine(_root, "take-audio.dat"));
        var textStore = new DictationRecoveryStore(Path.Combine(_root, "dictation.dat"));
        using var engine = new TranscriptionEngine(
            new StreamingHost(), backend, new ScriptedMicrophoneCapture(utteranceCount: 0),
            clipboard, recovery: textStore, takeAudio: takeAudio,
            voiceJudges: TestVoiceJudges.AnySound);
        var statuses = new ConcurrentQueue<string>();
        var finished = new ConcurrentQueue<TranscriptionOutcome>();
        engine.StatusChanged += statuses.Enqueue;
        engine.TranscriptionFinished += finished.Enqueue;

        RecoveredTake result = await engine.RecoverTakeFromAudioAsync(Utterances(2))
            .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        Assert.Equal(new RecoveredTake(RecoveredTakeStatus.Delivered, "bonjour\n\nDeckle".Length), result);
        Assert.Equal(1, clipboard.WriteCount);
        Assert.Equal("bonjour\n\nDeckle", clipboard.Text);
        Assert.Equal(3, backend.CallCount);
        // The first utterance has nothing to continue, as in a live take;
        // the call before it is the test inference.
        Assert.Equal("", backend.Contexts[1].PrimingText);

        // The HUD sees "transcribing", then the engine back to ready, and one
        // Finished with None: the caller announces the recovery itself.
        Assert.Equal([Loc.Get("Status_Transcribing"), Loc.Get("Status_Ready")], statuses.ToArray());
        Assert.Equal([TranscriptionOutcome.None], finished.ToArray());
        Assert.False(engine.IsBusy);

        // It reads the take audio file and rewrites neither file.
        Assert.False(takeAudio.Exists);
        Assert.False(textStore.Exists);
    }

    // A paragraph the segmenter put before an utterance that gives no text
    // belongs to the next utterance that does: the second utterance follows a
    // paragraph pause and transcribes to nothing, the third follows a short
    // pause, and the paragraph still separates the first and the third.
    [Fact]
    public async Task AParagraphBeforeADroppedUtteranceReachesTheNextText()
    {
        static float[] Silence(int ms) => new float[ms * 16];
        static float[] Sound(int ms) => Enumerable.Repeat(0.1f, ms * 16).ToArray();
        float[] audio =
        [
            .. Silence(800), .. Sound(800),
            .. Silence(5_600), .. Sound(800),
            .. Silence(800), .. Sound(800),
            .. Silence(800),
        ];
        var backend = new SequencedBackend([TestInference, "bonjour", "", "Deckle"]);
        var clipboard = new RecordingClipboardWriter();
        using var engine = new TranscriptionEngine(
            new StreamingHost(), backend, new ScriptedMicrophoneCapture(utteranceCount: 0), clipboard,
            voiceJudges: TestVoiceJudges.AnySound);
        var published = new ConcurrentQueue<TranscribedUtterance>();
        engine.UtteranceTranscribed += published.Enqueue;

        RecoveredTake result = await engine.RecoverTakeFromAudioAsync(audio)
            .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        Assert.Equal(RecoveredTakeStatus.Delivered, result.Status);
        Assert.Equal(4, backend.CallCount);
        Assert.Equal("bonjour\n\nDeckle", clipboard.Text);
        Assert.Equal(
            [new TranscribedUtterance(0, "bonjour", false), new TranscribedUtterance(2, "Deckle", true)],
            published.ToArray());
    }

    // The HUD bridge used to read the phase out of the localized sentence
    // (StartsWith "Transcribing"), which a translation or a rewording would
    // break silently. The phase is its own signal now, whatever the text says.
    [Fact]
    public async Task ThePhaseIsReportedApartFromTheLocalizedStatusText()
    {
        var backend = new SequencedBackend([TestInference, "bonjour", "Deckle"]);
        using var engine = new TranscriptionEngine(
            new StreamingHost(), backend, new ScriptedMicrophoneCapture(utteranceCount: 0),
            new RecordingClipboardWriter(),
            voiceJudges: TestVoiceJudges.AnySound);
        var statuses = new ConcurrentQueue<string>();
        var phases = new ConcurrentQueue<StatusPhase>();
        engine.StatusChanged += statuses.Enqueue;
        engine.StatusPhaseChanged += phases.Enqueue;

        await engine.RecoverTakeFromAudioAsync(Utterances(2))
            .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        Assert.Equal([StatusPhase.Transcribing, StatusPhase.Ready], phases.ToArray());
        // One phase per sentence: a phase never depends on what the sentence says.
        Assert.Equal(statuses.Count, phases.Count);
    }

    [Fact]
    public async Task AColdModelIsPrimedBeforeTheRecoveredAudioIsTranscribed()
    {
        // The first scripted text goes to the prime's test inference, not to the take.
        var backend = new SequencedBackend([TestInference, "bonjour", "Deckle"], modelLoaded: false);
        var clipboard = new RecordingClipboardWriter();
        using var engine = new TranscriptionEngine(
            new StreamingHost(), backend, new ScriptedMicrophoneCapture(utteranceCount: 0), clipboard,
            voiceJudges: TestVoiceJudges.AnySound);

        RecoveredTake result = await engine.RecoverTakeFromAudioAsync(Utterances(2))
            .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        Assert.Equal(RecoveredTakeStatus.Delivered, result.Status);
        Assert.Equal("bonjour\n\nDeckle", clipboard.Text);
        Assert.Equal(3, backend.CallCount);
    }

    [Fact]
    public async Task WhileItRunsAHotkeyAndASecondRecoveryAreRefused()
    {
        var backend = new SequencedBackend([TestInference, "bonjour", "Deckle"]);
        using var engine = new TranscriptionEngine(
            new StreamingHost(), backend, new ScriptedMicrophoneCapture(utteranceCount: 0),
            new RecordingClipboardWriter(),
            voiceJudges: TestVoiceJudges.AnySound);
        ToggleResult? hotkey = null;
        RecoveredTake? second = null;
        engine.StatusChanged += status =>
        {
            // Raised on the recovery's worker, while the engine owns the state.
            if (status != Loc.Get("Status_Transcribing")) return;
            hotkey = engine.RequestToggle();
            second = engine.RecoverTakeFromAudioAsync(Utterances(1)).GetAwaiter().GetResult();
        };

        await engine.RecoverTakeFromAudioAsync(Utterances(2))
            .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        Assert.Equal(ToggleResult.IgnoredBusy, hotkey);
        Assert.Equal(RecoveredTakeStatus.NotStarted, second?.Status);
    }

    [Fact]
    public async Task ARecoveryIsRefusedWhileADictationIsRecording()
    {
        var backend = new SequencedBackend([TestInference, "bonjour", "Deckle"]);
        using var engine = new TranscriptionEngine(
            new StreamingHost(), backend, new ScriptedMicrophoneCapture(utteranceCount: 2),
            new RecordingClipboardWriter(),
            voiceJudges: TestVoiceJudges.AnySound);
        Assert.Equal(ToggleResult.Started, engine.RequestToggle());
        await backend.AllCallsCompleted.Task.WaitAsync(
            TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        RecoveredTake result = await engine.RecoverTakeFromAudioAsync(Utterances(1));

        Assert.Equal(RecoveredTakeStatus.NotStarted, result.Status);
        Assert.True(engine.IsRecording);
    }

    [Fact]
    public async Task AudioWithoutSpeechReportsNoTextAndLeavesTheClipboardAlone()
    {
        var clipboard = new RecordingClipboardWriter();
        using var engine = new TranscriptionEngine(
            new StreamingHost(), new SequencedBackend([TestInference]),
            new ScriptedMicrophoneCapture(utteranceCount: 0), clipboard,
            voiceJudges: TestVoiceJudges.AnySound);

        RecoveredTake result = await engine.RecoverTakeFromAudioAsync(new float[16_000])
            .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        Assert.Equal(RecoveredTakeStatus.NoText, result.Status);
        Assert.Equal(0, clipboard.WriteCount);
        Assert.False(engine.IsBusy);
    }

    [Fact]
    public async Task AModelThatCannotLoadFailsTheRecoveryWithoutTouchingTheClipboard()
    {
        var clipboard = new RecordingClipboardWriter();
        using var engine = new TranscriptionEngine(
            new StreamingHost(),
            new SequencedBackend([], modelLoaded: false, loadFails: true),
            new ScriptedMicrophoneCapture(utteranceCount: 0),
            clipboard,
            voiceJudges: TestVoiceJudges.AnySound);
        try
        {
            RecoveredTake result = await engine.RecoverTakeFromAudioAsync(Utterances(2))
                .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

            Assert.Equal(RecoveredTakeStatus.Failed, result.Status);
            Assert.Equal(0, clipboard.WriteCount);
            Assert.False(engine.IsBusy);
        }
        finally
        {
            // The failed load opened a process-wide incident.
            UserIncidentRegistry.Instance.Close(UserIncidents.SpeechModel);
        }
    }

    // The recovery crosses the same per-take test inference as a live take. When
    // it fails twice the run is a handled failure: the caller keeps the audio,
    // the person gets one short message, and the engine is not left busy.
    [Fact]
    public async Task ATestInferenceThatFailsTwiceFailsTheRecoveryWithOneShortMessage()
    {
        using var listener = new TestEventListener("Deckle-Whisp");
        var clipboard = new RecordingClipboardWriter();
        // No scripted text: every backend call throws, the test inference included.
        using var engine = new TranscriptionEngine(
            new StreamingHost(),
            new SequencedBackend([]),
            new ScriptedMicrophoneCapture(utteranceCount: 0),
            clipboard,
            voiceJudges: TestVoiceJudges.AnySound);

        RecoveredTake result = await engine.RecoverTakeFromAudioAsync(Utterances(2))
            .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        Assert.Equal(RecoveredTakeStatus.Failed, result.Status);
        Assert.Equal(0, clipboard.WriteCount);
        Assert.False(engine.IsBusy);

        EventWrittenEventArgs message = Assert.Single(
            listener.Events, e => e.EventName == nameof(DeckleWhispSource.UserFeedbackEmitted));
        Assert.Equal(Loc.Get("Engine_TranscriptionUnavailable_Title"), Field(message, "title"));
        Assert.Equal(Loc.Get("Engine_RecoveryUnavailable_Body"), Field(message, "body"));

        EventWrittenEventArgs ended = Assert.Single(
            listener.Events, e => e.EventName == nameof(DeckleWhispSource.TakeEnded));
        Assert.Equal(TakeOutcomes.Failed, Field(ended, "outcome"));
        Assert.Equal(TakeEndReasons.TranscriptionUnavailable, Field(ended, "reason"));
        Assert.DoesNotContain(
            listener.Events, e => e.EventName == nameof(DeckleWhispSource.PipelineCrashed));
    }

    private static string Field(EventWrittenEventArgs e, string name)
        => Convert.ToString(e.Payload![e.PayloadNames!.IndexOf(name)])!;

    [Fact]
    public async Task AClipboardThatRefusesTheTextFailsTheRecovery()
    {
        using var engine = new TranscriptionEngine(
            new StreamingHost(),
            new SequencedBackend([TestInference, "bonjour", "Deckle"]),
            new ScriptedMicrophoneCapture(utteranceCount: 0),
            new RefusingClipboardWriter(),
            voiceJudges: TestVoiceJudges.AnySound);

        RecoveredTake result = await engine.RecoverTakeFromAudioAsync(Utterances(2))
            .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        Assert.Equal(RecoveredTakeStatus.Failed, result.Status);
        Assert.False(engine.IsBusy);
    }

    private sealed class RefusingClipboardWriter : IClipboardWriter
    {
        public ClipboardWriteResult TryWriteText(string text) =>
            new(ClipboardWriteStatus.OpenFailed, 0, 0, 0, Handle: 0);
    }
}
