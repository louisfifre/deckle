using System.Collections.Concurrent;
using Deckle.Llm;
using Deckle.Llm.Rewrite;
using Deckle.TestSupport;
using Xunit;
using static Deckle.Transcription.Tests.LiveTranscriptionPipelineTests;

namespace Deckle.Transcription.Tests;

[Trait("Category", "integration")]
public sealed class RewriteAlongsideTests
{
    [Fact]
    public async Task APressDuringASlowRewriteStartsANewRecording()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        var rewrite = new GatedRewriteService();
        using var run = new TwoTakes(RewritingHost(batchRewriting: false), rewrite);

        await run.RecordAsync("un", ct);
        await rewrite.Entered("un").WaitAsync(TimeSpan.FromSeconds(5), ct);
        await run.WaitIdleAsync(ct);

        Assert.Equal(ToggleResult.Started, run.Engine.RequestToggle());
        Assert.True(run.Engine.IsRecording);
        Assert.Equal(1, run.Engine.RunningRewrites);
    }

    [Fact]
    public async Task TwoRewritesFinishingInReverseOrderEachDeliverTheirOwnText()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        var rewrite = new GatedRewriteService();
        using var run = new TwoTakes(RewritingHost(batchRewriting: false), rewrite);

        await run.RecordBothAsync(rewrite, ct);
        rewrite.Release("deux");
        await run.FinishedCount(1).WaitAsync(TimeSpan.FromSeconds(5), ct);
        rewrite.Release("un");
        await run.FinishedCount(2).WaitAsync(TimeSpan.FromSeconds(5), ct);

        string[] started = run.Started.Select(s => s.TranscriptionId).ToArray();
        Assert.Equal(2, started.Distinct().Count());
        Assert.Equal(
            [new RewriteJobFinished(started[1], true), new RewriteJobFinished(started[0], true)],
            run.Finished);
        Assert.Equal(["un", "deux", "p[deux]", "p[un]"], run.Clipboard.Texts);
        Assert.Equal("p[un]", run.Clipboard.Text);
    }

    [Fact]
    public async Task TheNextTakesWordsNeverReachTheRewriteStillRunning()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        var rewrite = new GatedRewriteService();
        using var run = new TwoTakes(RewritingHost(batchRewriting: true), rewrite);

        await run.RecordBothAsync(rewrite, ct);
        rewrite.Release("un");
        rewrite.Release("deux");
        await run.FinishedCount(2).WaitAsync(TimeSpan.FromSeconds(5), ct);

        Assert.Equal(new[] { "deux", "un" }, rewrite.Inputs.Order());
        Assert.Contains("p[un]", run.Clipboard.Texts);
        Assert.Contains("p[deux]", run.Clipboard.Texts);
        Assert.DoesNotContain(run.Clipboard.Texts, text => text.Contains("un") && text.Contains("deux"));
    }

    [Fact]
    public async Task AFailedRewriteLeavesTheOtherTakeUntouched()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        var rewrite = new GatedRewriteService(failing: "un");
        using var run = new TwoTakes(RewritingHost(batchRewriting: false), rewrite);

        await run.RecordBothAsync(rewrite, ct);
        rewrite.Release("un");
        await run.FinishedCount(1).WaitAsync(TimeSpan.FromSeconds(5), ct);
        rewrite.Release("deux");
        await run.FinishedCount(2).WaitAsync(TimeSpan.FromSeconds(5), ct);

        string[] started = run.Started.Select(s => s.TranscriptionId).ToArray();
        Assert.Equal(
            [new RewriteJobFinished(started[0], false), new RewriteJobFinished(started[1], true)],
            run.Finished);
        Assert.Equal(["un", "deux", "p[deux]"], run.Clipboard.Texts);
    }

    [Fact]
    public async Task ClosingTheEngineCancelsTheRewritesStillRunning()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using var listener = new TestEventListener("Deckle-Whisp");
        var rewrite = new GatedRewriteService();
        var run = new TwoTakes(RewritingHost(batchRewriting: false), rewrite);

        await run.RecordAsync("un", ct);
        await rewrite.Entered("un").WaitAsync(TimeSpan.FromSeconds(5), ct);
        string id = Assert.Single(run.Started).TranscriptionId;

        await Task.Run(run.Engine.Dispose, ct);
        rewrite.Release("un");

        await WaitUntilAsync(
            () => listener.Events.Any(e =>
                e.EventName == nameof(DeckleWhispSource.RewriteJobEnded)
                && (string?)e.Payload![0] == id
                && (string?)e.Payload![1] == RewriteJobOutcomes.Cancelled),
            ct);
        Assert.Equal(["un"], run.Clipboard.Texts);
        Assert.Empty(run.Finished);
    }

    private static async Task WaitUntilAsync(Func<bool> condition, CancellationToken ct)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(5);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline) throw new TimeoutException("The condition never held.");
            await Task.Delay(10, ct);
        }
    }

    private sealed class TwoTakes : IDisposable
    {
        private readonly ConcurrentQueue<RewriteJobStarted> _started = new();
        private readonly ConcurrentQueue<RewriteJobFinished> _finished = new();
        private readonly ConcurrentDictionary<string, TaskCompletionSource> _heard = new();
        private readonly GatedRewriteService _rewrite;

        public TwoTakes(StreamingHost host, GatedRewriteService rewrite)
        {
            _rewrite = rewrite;
            host.Llm.Profiles[0].Id = "p";
            host.Llm.Dictation.Steps[0].ProfileId = "p";
            Clipboard = new RecordingClipboardWriter();
            Engine = new TranscriptionEngine(
                host,
                new SequencedBackend([TestInference, "un", TestInference, "deux"]),
                new ScriptedMicrophoneCapture(utteranceCount: 1),
                Clipboard,
                rewrite,
                voiceJudges: TestVoiceJudges.AnySound);
            Engine.RewriteStarted += _started.Enqueue;
            Engine.RewriteFinished += _finished.Enqueue;
            Engine.UtteranceTranscribed += u => Heard(u.Text).TrySetResult();
        }

        public TranscriptionEngine Engine { get; }
        public RecordingClipboardWriter Clipboard { get; }
        public RewriteJobStarted[] Started => _started.ToArray();
        public RewriteJobFinished[] Finished => _finished.ToArray();

        private TaskCompletionSource Heard(string text) =>
            _heard.GetOrAdd(text, _ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously));

        public async Task RecordAsync(string said, CancellationToken ct)
        {
            Assert.Equal(ToggleResult.Started, Engine.RequestToggle());
            await Heard(said).Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
            Assert.Equal(ToggleResult.Stopped, Engine.RequestToggle());
        }

        public async Task RecordBothAsync(GatedRewriteService rewrite, CancellationToken ct)
        {
            await RecordAsync("un", ct);
            await rewrite.Entered("un").WaitAsync(TimeSpan.FromSeconds(5), ct);
            await WaitIdleAsync(ct);
            await RecordAsync("deux", ct);
            await rewrite.Entered("deux").WaitAsync(TimeSpan.FromSeconds(5), ct);
        }

        public Task WaitIdleAsync(CancellationToken ct) => WaitUntilAsync(() => !Engine.IsBusy, ct);

        public Task FinishedCount(int count) => WaitUntilAsync(() => _finished.Count >= count, CancellationToken.None);

        public void Dispose()
        {
            _rewrite.Dispose();
            Engine.Dispose();
        }
    }

    private sealed class GatedRewriteService(string? failing = null) : IRewriteService, IDisposable
    {
        private readonly ConcurrentDictionary<string, ManualResetEventSlim> _gates = new();
        private readonly ConcurrentDictionary<string, TaskCompletionSource> _entered = new();
        private readonly ConcurrentQueue<string> _inputs = new();

        public string[] Inputs => _inputs.ToArray();

        public Task Entered(string text) => EnteredSource(text).Task;

        public void Release(string text) => Gate(text).Set();

        private ManualResetEventSlim Gate(string text) => _gates.GetOrAdd(text, _ => new ManualResetEventSlim(false));

        private TaskCompletionSource EnteredSource(string text) =>
            _entered.GetOrAdd(text, _ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously));

        public GenerationResult Rewrite(string text, RewriteProfile profile)
        {
            _inputs.Enqueue(text);
            EnteredSource(text).TrySetResult();
            if (!Gate(text).Wait(TimeSpan.FromSeconds(10)))
                throw new TimeoutException("The gated rewrite was never released.");
            if (text == failing) return new GenerationResult(null, 1, 0, 0, 0, 0, 0);
            return new GenerationResult(profile.Id + "[" + text + "]", 1, 0, 0, 0, 0, 0);
        }

        public GenerationResult RewriteParagraph(string paragraph, CancellationToken cancellationToken) => default;

        public void Dispose()
        {
            foreach (ManualResetEventSlim gate in _gates.Values)
            {
                gate.Set();
            }
        }
    }
}
