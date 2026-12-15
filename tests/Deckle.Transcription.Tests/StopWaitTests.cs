using Deckle.Diagnostics;
using Deckle.TestSupport;
using Xunit;
using static Deckle.Transcription.Tests.LiveTranscriptionPipelineTests;
using Deckle.Localization;

namespace Deckle.Transcription.Tests;

// The wait between Stop and the delivered text is written once per dictation,
// never for a file run. A real engine on a scripted capture, the Whisp
// provider listened to as the fake sink.
//
// In the observability collection because the listener is process-wide.
[Collection(OperationalObservabilityCollection.Name)]
[Trait("Category", "observability")]
public sealed class StopWaitTests : IDisposable
{
    private readonly string _root =
        Path.Combine(AppContext.BaseDirectory, $"stop-wait-{Guid.NewGuid():N}");

    // StopWait is a summary record: admitted only while the Transcription
    // activity logs at Summary or more.
    public StopWaitTests()
        => OperationalLogAdmission.Configure(
            static activity => activity == OperationalLogActivity.Transcription);

    public void Dispose()
    {
        OperationalLogAdmission.Configure(static _ => false);
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task ADictationWithoutARewriteWritesOneStopWaitOnPathNone()
    {
        CancellationToken cancellation = TestContext.Current.CancellationToken;
        var host = new StreamingHost();
        var backend = new SequencedBackend([TestInference, "bonjour"]);
        using var engine = new TranscriptionEngine(
            host,
            backend,
            new ScriptedMicrophoneCapture(utteranceCount: 1),
            new RecordingClipboardWriter(),
            voiceJudges: TestVoiceJudges.AnySound);
        var finished = new TaskCompletionSource<TranscriptionOutcome>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        engine.StatusChanged += status =>
        {
            if (status == Loc.Get("Status_Ready")) ready.TrySetResult();
        };
        engine.TranscriptionFinished += result => finished.TrySetResult(result);
        using var listener = new TestEventListener("Deckle-Whisp");

        Assert.Equal(ToggleResult.Started, engine.RequestToggle());
        await backend.AllCallsCompleted.Task.WaitAsync(TimeSpan.FromSeconds(5), cancellation);
        Assert.Equal(ToggleResult.Stopped, engine.RequestToggle());
        await finished.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellation);
        await ready.Task.WaitAsync(TimeSpan.FromSeconds(5), cancellation);

        var written = Assert.Single(
            listener.Events, e => e.EventName == nameof(DeckleWhispSource.StopWait));
        Assert.Equal(StopWaitPaths.None, written.Payload![written.PayloadNames!.IndexOf("path")]);
        Assert.Equal(0, written.Payload![written.PayloadNames!.IndexOf("waited")]);
    }

    [Fact]
    public async Task AFileRunWritesNoStopWait()
    {
        CancellationToken cancellation = TestContext.Current.CancellationToken;
        var host = new StreamingHost();
        string wav = Path.Combine(_root, "source.wav");
        WriteToneWav(wav);
        var backend = new SequencedBackend([TestInference, "un", "deux", "trois", "quatre", "cinq", "six"]);
        using var engine = new TranscriptionEngine(
            host,
            backend,
            new ScriptedMicrophoneCapture(utteranceCount: 0),
            new RecordingClipboardWriter(),
            voiceJudges: TestVoiceJudges.AnySound);
        var finished = new TaskCompletionSource<TranscriptionOutcome>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        engine.TranscriptionFinished += result => finished.TrySetResult(result);
        using var listener = new TestEventListener("Deckle-Whisp");

        Assert.Equal(1, engine.EnqueueFileTranscriptions([wav]));
        await finished.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellation);

        Assert.DoesNotContain(listener.Events, e => e.EventName == nameof(DeckleWhispSource.StopWait));
        // The run did reach the end of its pipeline, where StopWait would be written.
        Assert.Contains(listener.Events, e => e.EventName == nameof(DeckleWhispSource.PipelineOutputs));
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
