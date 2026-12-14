using Deckle.Audio;
using Deckle.Transcription;
using Xunit;

namespace Deckle.Transcription.Tests;

[Trait("Category", "regression")]
public sealed class SegmentedTranscriptionSessionTests
{
    private const int FrameSamples = 800;

    [Fact]
    public async Task AnyCaptureFrameProducerReachesTheSameOrderedConsumer()
    {
        var releaseConsumer = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var consumed = new List<int>();
        var session = new SegmentedTranscriptionSession<int>(
            Settings(),
            0.5f,
            new VoiceJudge(Loudest),
            async (reader, onDequeue) =>
            {
                await releaseConsumer.Task;
                await foreach (Utterance utterance in reader.ReadAllAsync())
                {
                    onDequeue();
                    consumed.Add(utterance.Index);
                }
                return consumed.Count;
            });

        EmitUtterance(session);
        EmitUtterance(session);

        Assert.Equal(2, session.Backlog);

        session.Complete();
        releaseConsumer.SetResult();
        int count = await session.Completion;

        Assert.Equal(2, count);
        Assert.Equal([0, 1], consumed);
        Assert.Equal(0, session.Backlog);
    }

    [Fact]
    public async Task CompleteFlushesTheOpenUtteranceBeforeClosingTheConsumer()
    {
        var consumed = new List<Utterance>();
        var session = new SegmentedTranscriptionSession<int>(
            Settings(),
            0.5f,
            new VoiceJudge(Loudest),
            async (reader, onDequeue) =>
            {
                await foreach (Utterance utterance in reader.ReadAllAsync())
                {
                    onDequeue();
                    consumed.Add(utterance);
                }
                return consumed.Count;
            });

        for (int i = 0; i < 6; i++)
            session.Push(Frame(voiced: true));

        session.Complete();

        Assert.Equal(1, await session.Completion);
        Assert.Single(consumed);
    }

    [Fact]
    public async Task CompleteReleasesTheSessionsVoiceJudge()
    {
        var owner = new DisposalProbe();
        var session = new SegmentedTranscriptionSession<int>(
            Settings(),
            0.5f,
            new VoiceJudge(Loudest, owner),
            async (reader, onDequeue) =>
            {
                await foreach (Utterance _ in reader.ReadAllAsync())
                    onDequeue();
                return 0;
            });

        EmitUtterance(session);
        Assert.False(owner.Disposed);

        session.Complete();
        await session.Completion;

        Assert.True(owner.Disposed);
    }

    private sealed class DisposalProbe : IDisposable
    {
        public bool Disposed { get; private set; }
        public void Dispose() => Disposed = true;
    }

    private static void EmitUtterance(
        SegmentedTranscriptionSession<int> session)
    {
        for (int i = 0; i < 6; i++)
            session.Push(Frame(voiced: true));
        for (int i = 0; i < 12; i++)
            session.Push(Frame(voiced: false));
    }

    private static CaptureFrame Frame(bool voiced)
    {
        var samples = new float[FrameSamples];
        if (voiced) Array.Fill(samples, 0.9f);
        return new(samples, voiced ? 0.9f : 0f);
    }

    private static float Loudest(ReadOnlySpan<float> window)
    {
        float max = 0f;
        foreach (float sample in window) max = Math.Max(max, sample);
        return max;
    }

    private static SegmenterSettings Settings() => new() { CutSilenceMs = 500 };
}
