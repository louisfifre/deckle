using Deckle.Audio;
using Xunit;
using static Deckle.Transcription.Tests.LiveTranscriptionPipelineTests;

namespace Deckle.Transcription.Tests;

[Collection(OperationalObservabilityCollection.Name)]
[Trait("Category", "integration")]
public sealed class SystemAwakeDuringTranscriptionTests : IDisposable
{
    private readonly string _root =
        Path.Combine(AppContext.BaseDirectory, $"system-awake-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task TheRequestIsHeldWhileTheDictationRunsAndLetGoAfterTheStop()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        var awake = new CountingAwakeRequest();
        var backend = new SequencedBackend([TestInference, "bonjour", "Deckle"]);
        using var engine = new TranscriptionEngine(
            new StreamingHost(), backend, new ScriptedMicrophoneCapture(utteranceCount: 2),
            new RecordingClipboardWriter(), systemAwake: awake,
            voiceJudges: TestVoiceJudges.AnySound);

        Assert.Equal(0, awake.Active);
        Assert.Equal(ToggleResult.Started, engine.RequestToggle());
        await backend.AllCallsCompleted.Task.WaitAsync(Wait, ct);

        Assert.True(engine.IsRecording);
        Assert.Equal(1, awake.Active);

        Assert.Equal(ToggleResult.Stopped, engine.RequestToggle());
        await awake.Released.Task.WaitAsync(Wait, ct);

        Assert.Equal(0, awake.Active);
        Assert.Equal(1, awake.Holds);
    }

    [Fact]
    public async Task TheRequestIsLetGoWhenTheDictationEndsOnAMicrophoneError()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        var awake = new CountingAwakeRequest();
        using var engine = new TranscriptionEngine(
            new StreamingHost(),
            new SequencedBackend([TestInference, "bonjour", "Deckle"]),
            new ScriptedMicrophoneCapture(utteranceCount: 2, CaptureOutcome.MicError),
            new RecordingClipboardWriter(), systemAwake: awake,
            voiceJudges: TestVoiceJudges.AnySound);

        Assert.Equal(ToggleResult.Started, engine.RequestToggle());
        await awake.HeldOnce.Task.WaitAsync(Wait, ct);
        engine.RequestToggle();
        await awake.Released.Task.WaitAsync(Wait, ct);

        Assert.Equal(0, awake.Active);
        Assert.Equal(1, awake.Holds);
    }

    [Fact]
    public async Task TheRequestIsLetGoWhenTheAppClosesDuringTheDictation()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        var awake = new CountingAwakeRequest();
        var engine = new TranscriptionEngine(
            new StreamingHost(),
            new SequencedBackend([TestInference, "bonjour", "Deckle"]),
            new ScriptedMicrophoneCapture(utteranceCount: 2),
            new RecordingClipboardWriter(), systemAwake: awake,
            voiceJudges: TestVoiceJudges.AnySound);

        Assert.Equal(ToggleResult.Started, engine.RequestToggle());
        await awake.HeldOnce.Task.WaitAsync(Wait, ct);
        await Task.Run(engine.Dispose, ct);

        Assert.Equal(0, awake.Active);
        Assert.Equal(1, awake.Holds);
    }

    [Fact]
    public void NothingIsHeldWhenNoDictationStarts()
    {
        var awake = new CountingAwakeRequest();
        using var engine = new TranscriptionEngine(
            new StreamingHost(),
            new SequencedBackend([TestInference]),
            new ScriptedMicrophoneCapture(utteranceCount: 2) { ProbeFails = true },
            new RecordingClipboardWriter(), systemAwake: awake,
            voiceJudges: TestVoiceJudges.AnySound);

        Assert.Equal(ToggleResult.IgnoredBusy, engine.RequestToggle());

        Assert.Equal(0, awake.Holds);
    }

    [Fact]
    public async Task TheRequestIsHeldWhileAFileIsTranscribedAndLetGoAfter()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string wav = Path.Combine(_root, "source.wav");
        ToneWav.Write(wav);
        var awake = new CountingAwakeRequest();
        using var engine = new TranscriptionEngine(
            new StreamingHost(),
            new SequencedBackend([TestInference, "bonjour", "deux", "trois"]),
            new ScriptedMicrophoneCapture(utteranceCount: 0),
            new RecordingClipboardWriter(), systemAwake: awake,
            voiceJudges: TestVoiceJudges.AnySound);
        int activeWhileTranscribing = -1;

        string? text = await engine
            .TranscribeFileToTextAsync(wav, _ => Volatile.Write(ref activeWhileTranscribing, awake.Active))
            .WaitAsync(Wait, ct);
        await awake.Released.Task.WaitAsync(Wait, ct);

        Assert.False(string.IsNullOrWhiteSpace(text));
        Assert.Equal(1, Volatile.Read(ref activeWhileTranscribing));
        Assert.Equal(0, awake.Active);
        Assert.Equal(1, awake.Holds);
    }

    [Fact]
    public async Task TheRequestIsLetGoWhenAFileCannotBeRead()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        var awake = new CountingAwakeRequest();
        using var engine = new TranscriptionEngine(
            new StreamingHost(),
            new SequencedBackend([TestInference]),
            new ScriptedMicrophoneCapture(utteranceCount: 0),
            new RecordingClipboardWriter(), systemAwake: awake,
            voiceJudges: TestVoiceJudges.AnySound);

        string? text = await engine
            .TranscribeFileToTextAsync(Path.Combine(_root, "missing.wav"))
            .WaitAsync(Wait, ct);
        await awake.Released.Task.WaitAsync(Wait, ct);

        Assert.Null(text);
        Assert.Equal(0, awake.Active);
        Assert.Equal(1, awake.Holds);
    }

    [Fact]
    public void WindowsAcceptsTheRealRequestAndItIsLetGo()
    {
        var held = Assert.IsType<PowerSystemAwakeRequest.Held>(PowerSystemAwakeRequest.Instance.Hold());
        Assert.True(held.IsSet);

        held.Dispose();

        Assert.False(held.IsSet);
    }

    private sealed class CountingAwakeRequest : ISystemAwakeRequest
    {
        private int _active;
        private int _holds;

        public int Active => Volatile.Read(ref _active);
        public int Holds => Volatile.Read(ref _holds);
        public TaskCompletionSource HeldOnce { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Released { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public IDisposable Hold()
        {
            Interlocked.Increment(ref _holds);
            Interlocked.Increment(ref _active);
            HeldOnce.TrySetResult();
            return new Release(this);
        }

        private sealed class Release(CountingAwakeRequest owner) : IDisposable
        {
            private int _done;

            public void Dispose()
            {
                if (Interlocked.Exchange(ref _done, 1) != 0) return;
                Interlocked.Decrement(ref owner._active);
                owner.Released.TrySetResult();
            }
        }
    }
}
