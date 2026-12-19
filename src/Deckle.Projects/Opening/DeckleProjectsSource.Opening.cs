using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Projects;

public sealed partial class DeckleProjectsSource
{
    public const int EvtProjectLinkOpened = 40;
    public const int EvtProjectLinkFailed = 41;

    [Event(EvtProjectLinkOpened,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Push,
           Message = "kind={0}")]
    public void ProjectLinkOpened(string kind)
    {
        if (IsEnabled()) WriteEvent(EvtProjectLinkOpened, kind);
    }

    [Event(EvtProjectLinkFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Push,
           Message = "A project link could not be opened\nkind={0} | reason={1}")]
    public void ProjectLinkFailed(string kind, string reason)
    {
        if (IsEnabled()) WriteEvent(EvtProjectLinkFailed, kind, reason);
    }
}
