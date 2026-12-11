using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Projects;

public sealed partial class DeckleProjectsSource
{
    public const int EvtProjectsRead      = 10;
    public const int EvtGitUnavailable    = 11;
    public const int EvtManifestUnreadable = 12;
    public const int EvtAgentReadingDone  = 13;
    public const int EvtReadingFailed     = 14;

    [Event(EvtProjectsRead,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "projects={0} | elapsed_ms={1}")]
    public void ProjectsRead(long projects, long elapsed_ms)
    {
        if (IsEnabled()) WriteEvent(EvtProjectsRead, projects, elapsed_ms);
    }

    [Event(EvtGitUnavailable,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "Git could not be read for a project; its git readouts stay empty\nreason={0}")]
    public void GitUnavailable(string reason)
    {
        if (IsEnabled()) WriteEvent(EvtGitUnavailable, reason);
    }

    [Event(EvtManifestUnreadable,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "format={0}")]
    public void ManifestUnreadable(string format)
    {
        if (IsEnabled()) WriteEvent(EvtManifestUnreadable, format);
    }

    [Event(EvtReadingFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "A project's folder could not be read; its previous readouts stay\nex_type={0}")]
    public void ReadingFailed(string ex_type)
    {
        if (IsEnabled()) WriteEvent(EvtReadingFailed, ex_type);
    }

    [Event(EvtAgentReadingDone,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "tokens={0} | truncated={1} | elapsed_ms={2}")]
    public void AgentReadingDone(long tokens, bool truncated, long elapsed_ms)
    {
        if (IsEnabled()) WriteEvent(EvtAgentReadingDone, tokens, truncated, elapsed_ms);
    }
}
