using System.Collections.Concurrent;
using System.Diagnostics.Tracing;
using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.TestSupport;
using Xunit;
using static Deckle.Transcription.Tests.LiveTranscriptionPipelineTests;
using Deckle.Localization;

namespace Deckle.Transcription.Tests;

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

    private static float[] Utterances(int count)
    {
        var audio = new List<float>();
        for (int utterance = 0; utterance < count; utterance++)
        {
            audio.AddRange(Enumerable.Repeat(0.1f, 6 * 800));
            audio.AddRange(new float[800]);
        }
        return audio.ToArray();
    }

    [Fact]
    public async Task TheRecoveredTextGoesToTheClipboardAndTheCallerAnnouncesIt()
    {
        var backend = new SequencedBackend([TestInference, "bonjour", "Deckle"]);
        var clipboard = new RecordingClipboardWriter();
        var takeAudio = new TakeAudioRecoveryStore(Path.Combine(_root, "take-audio.dat"));
        var textStore = new DictationRecoveryStore(Path.Combine(_root, "dictation.dat"));
        using var engine = new TranscriptionEngine(
            new StreamingHost(), backend, new ScriptedMicrophoneCapture(utteranceCount: 0),
            clipboard, recovery: textStore, takeAudio: takeAudio);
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
        Assert.Equal("", backend.Contexts[1].PrimingText);

        Assert.Equal([Loc.Get("Status_Transcribing"), Loc.Get("Status_Ready")], statuses.ToArray());
        Assert.Equal([TranscriptionOutcome.None], finished.ToArray());
        Assert.False(engine.IsBusy);

        Assert.False(takeAudio.Exists);
        Assert.False(textStore.Exists);
    }

    [Fact]
    public async Task ThePhaseIsReportedApartFromTheLocalizedStatusText()
    {
        var backend = new SequencedBackend([TestInference, "bonjour", "Deckle"]);
        using var engine = new TranscriptionEngine(
            new StreamingHost(), backend, new ScriptedMicrophoneCapture(utteranceCount: 0),
            new RecordingClipboardWriter());
        var statuses = new ConcurrentQueue<string>();
        var phases = new ConcurrentQueue<StatusPhase>();
        engine.StatusChanged += statuses.Enqueue;
        engine.StatusPhaseChanged += phases.Enqueue;

        await engine.RecoverTakeFromAudioAsync(Utterances(2))
            .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        Assert.Equal([StatusPhase.Transcribing, StatusPhase.Ready], phases.ToArray());
        Assert.Equal(statuses.Count, phases.Count);
    }

    [Fact]
    public async Task AColdModelIsPrimedBeforeTheRecoveredAudioIsTranscribed()
    {
        var backend = new SequencedBackend([TestInference, "bonjour", "Deckle"], modelLoaded: false);
        var clipboard = new RecordingClipboardWriter();
        using var engine = new TranscriptionEngine(
            new StreamingHost(), backend, new ScriptedMicrophoneCapture(utteranceCount: 0), clipboard);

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
            new RecordingClipboardWriter());
        ToggleResult? hotkey = null;
        RecoveredTake? second = null;
        engine.StatusChanged += status =>
        {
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
            new RecordingClipboardWriter());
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
            new ScriptedMicrophoneCapture(utteranceCount: 0), clipboard);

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
            clipboard);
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
            UserIncidentRegistry.Instance.Close(UserIncidents.SpeechModel);
        }
    }

    [Fact]
    public async Task ATestInferenceThatFailsTwiceFailsTheRecoveryWithOneShortMessage()
    {
        using var listener = new TestEventListener("Deckle-Whisp");
        var clipboard = new RecordingClipboardWriter();
        using var engine = new TranscriptionEngine(
            new StreamingHost(),
            new SequencedBackend([]),
            new ScriptedMicrophoneCapture(utteranceCount: 0),
            clipboard);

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
            new RefusingClipboardWriter());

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
