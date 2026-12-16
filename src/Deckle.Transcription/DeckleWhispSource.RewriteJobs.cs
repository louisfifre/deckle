using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Transcription;

public sealed partial class DeckleWhispSource
{
    public const int EvtRewriteJobStarted                = 265;
    public const int EvtRewriteJobEnded                  = 266;
    public const int EvtRewriteJobFailed                 = 267;
    public const int EvtRewriteJobsLeftRunning           = 268;
    public const int EvtDictationStartedAlongsideRewrites = 269;

    [Event(EvtRewriteJobStarted,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Tags = ObservationTags.Milestone,
           Message = "Rewrite job started")]
    public void RewriteJobStarted(string transcription_id, int running)
    {
        if (IsEnabled()) WriteEvent(EvtRewriteJobStarted, transcription_id, running);
    }

    [Event(EvtRewriteJobEnded,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Tags = ObservationTags.Milestone,
           Message = "Rewrite job ended")]
    public void RewriteJobEnded(string transcription_id, string outcome, long duration_ms, int running)
    {
        if (IsEnabled()) WriteEvent(EvtRewriteJobEnded, transcription_id, outcome, duration_ms, running);
    }

    [Event(EvtRewriteJobFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "The rewrite stopped on an unexpected error, so the dictation keeps its raw text\ntranscription_id={0} | ex_type={1} | ex_message={2}")]
    public void RewriteJobFailed(string transcription_id, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtRewriteJobFailed, transcription_id, ex_type, ex_message);
    }

    [Event(EvtRewriteJobsLeftRunning,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "Rewrites still running at exit were cancelled but did not stop in time, so their results are dropped\nrunning={0} | wait_ms={1}")]
    public void RewriteJobsLeftRunning(int running, int wait_ms)
    {
        if (IsEnabled()) WriteEvent(EvtRewriteJobsLeftRunning, running, wait_ms);
    }

    [Event(EvtDictationStartedAlongsideRewrites,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "A dictation started while earlier rewrites were still running")]
    public void DictationStartedAlongsideRewrites(int running)
    {
        if (IsEnabled()) WriteEvent(EvtDictationStartedAlongsideRewrites, running);
    }
}

public static class RewriteJobOutcomes
{
    public const string Rewritten = "rewritten";

    public const string RawKept = "raw_kept";

    public const string Cancelled = "cancelled";
}
