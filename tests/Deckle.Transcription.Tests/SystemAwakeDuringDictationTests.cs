using Deckle.Audio;
using Xunit;
using static Deckle.Transcription.Tests.LiveTranscriptionPipelineTests;

namespace Deckle.Transcription.Tests;

// The computer does not go to sleep by itself while a dictation runs
// (specs/dictation/deckle-dictation.md, Speaking 6): the engine holds the
// request for the whole take and lets it go however the take ends, and never
// outside one. The fakes are the ones of the live pipeline tests.
//
// In the observability collection because the engine writes Whisp events and
// the take-log tests listen to the provider process-wide.
[Collection(OperationalObservabilityCollection.Name)]
[Trait("Category", "integration")]
public sealed class SystemAwakeDuringDictationTests
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task TheRequestIsHeldWhileTheDictationRunsAndLetGoAfterTheStop()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        var awake = new CountingAwakeRequest();
        var backend = new SequencedBackend([TestInference, "bonjour", "Deckle"]);
        using var engine = new TranscriptionEngine(
            new StreamingHost(), backend, new ScriptedMicrophoneCapture(utteranceCount: 2),
            new RecordingClipboardWriter(), systemAwake: awake);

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
            new RecordingClipboardWriter(), systemAwake: awake);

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
            new RecordingClipboardWriter(), systemAwake: awake);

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
            new RecordingClipboardWriter(), systemAwake: awake);

        Assert.Equal(ToggleResult.IgnoredBusy, engine.RequestToggle());

        Assert.Equal(0, awake.Holds);
    }

    // The real Windows power request: created, set, then cleared. It holds the
    // machine awake for the instant of the test only.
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
