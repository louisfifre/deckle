using Deckle.Diagnostics;
using Deckle.Llm.Rewrite;
using Deckle.Localization;

namespace Deckle.Transcription;

public sealed record RewriteJobStarted(string TranscriptionId, string ProfileName);

public sealed record RewriteJobFinished(string TranscriptionId, bool Rewritten);

public sealed partial class TranscriptionEngine
{
    public event Action<RewriteJobStarted>? RewriteStarted;

    public event Action<RewriteJobFinished>? RewriteFinished;

    private const int DISPOSE_REWRITE_WAIT_MS = 2_000;

    private sealed record RewriteJob(
        DictationRecord Dictation, RewriteProfile Profile, Func<Func<string, bool>, FinalizeRewrite> Run)
    {
        public string TranscriptionId => Dictation.Take.TranscriptionId;
    }

    private sealed record RunningRewrite(Task Task, CancellationTokenSource Cancellation);

    private readonly object _rewriteJobsGate = new();
    private readonly Dictionary<string, RunningRewrite> _rewriteJobs = new();

    public int RunningRewrites
    {
        get { lock (_rewriteJobsGate) return _rewriteJobs.Count; }
    }

    private void StartRewriteJob(RewriteJob job)
    {
        RaiseStatus(StatusPhase.Rewriting, Loc.Format("Status_Rewriting_Format", job.Profile.Name));
        RewriteStarted?.Invoke(new RewriteJobStarted(job.TranscriptionId, job.Profile.Name));

        var cancellation = new CancellationTokenSource();
        int running;
        lock (_rewriteJobsGate)
        {
            Task task = Task.Run(() => RunRewriteJob(job, cancellation.Token));
            _rewriteJobs[job.TranscriptionId] = new RunningRewrite(task, cancellation);
            running = _rewriteJobs.Count;
        }
        DeckleWhispSource.Log.RewriteJobStarted(job.TranscriptionId, running);
    }

    private void RunRewriteJob(RewriteJob job, CancellationToken cancellation)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        FinalizeRewrite rewrite;
        try
        {
            rewrite = job.Run(text => !cancellation.IsCancellationRequested && CopyToClipboard(text));
        }
        catch (Exception ex)
        {
            DeckleWhispSource.Log.RewriteJobFailed(job.TranscriptionId, ExceptionTypeName.Of(ex), ex.Message);
            rewrite = FinalizeRewrite.Verbatim(job.Dictation.Delivered);
        }
        stopwatch.Stop();

        string outcome = cancellation.IsCancellationRequested ? RewriteJobOutcomes.Cancelled
            : rewrite.Text != job.Dictation.Delivered ? RewriteJobOutcomes.Rewritten
            : RewriteJobOutcomes.RawKept;
        int running = ForgetRewriteJob(job.TranscriptionId);
        DeckleWhispSource.Log.RewriteJobEnded(job.TranscriptionId, outcome, stopwatch.ElapsedMilliseconds, running);
        if (outcome == RewriteJobOutcomes.Cancelled) return;

        bool ownsMainSurfaces = OwnsMainSurfaces(job.TranscriptionId);
        if (ownsMainSurfaces && rewrite.Text != job.Dictation.RawText)
            RaiseTranscriptChanged(rewrite.Text, TranscriptChangeKind.Revised);
        RecordDictation(job.Dictation, rewrite, stopwatch.ElapsedMilliseconds);
        RewriteFinished?.Invoke(new RewriteJobFinished(job.TranscriptionId, outcome == RewriteJobOutcomes.Rewritten));
        if (ownsMainSurfaces)
            RaiseFinished(TranscriptionOutcome.ClipboardOnly);
    }

    private int ForgetRewriteJob(string transcriptionId)
    {
        lock (_rewriteJobsGate)
        {
            if (_rewriteJobs.Remove(transcriptionId, out RunningRewrite? done))
                done.Cancellation.Dispose();
            return _rewriteJobs.Count;
        }
    }

    private bool OwnsMainSurfaces(string transcriptionId) =>
        Volatile.Read(ref _transcriptionId) == transcriptionId
        && (PipelineState)Volatile.Read(ref _state) is not (PipelineState.Starting or PipelineState.Recording);

    private void CancelRewriteJobs()
    {
        Task[] tasks;
        lock (_rewriteJobsGate)
        {
            foreach (RunningRewrite job in _rewriteJobs.Values)
                job.Cancellation.Cancel();
            tasks = _rewriteJobs.Values.Select(job => job.Task).ToArray();
        }
        if (tasks.Length == 0) return;

        try
        {
            if (Task.WaitAll(tasks, DISPOSE_REWRITE_WAIT_MS)) return;
        }
        catch (AggregateException ex)
        {
            DeckleWhispSource.Log.TeardownExceptionIgnored(
                "rewrite_jobs", ExceptionTypeName.Of(ex.InnerException), ex.InnerException?.Message ?? "");
            return;
        }
        DeckleWhispSource.Log.RewriteJobsLeftRunning(tasks.Count(task => !task.IsCompleted), DISPOSE_REWRITE_WAIT_MS);
    }
}
