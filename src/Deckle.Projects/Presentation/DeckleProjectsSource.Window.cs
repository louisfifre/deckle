using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Projects;

public sealed partial class DeckleProjectsSource
{
    public const int EvtProjectsPageShown  = 50;
    public const int EvtProjectsPageFailed = 51;
    public const int EvtFolderPickFailed   = 52;

    [Event(EvtProjectsPageShown,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "kind={0} | elapsed_ms={1}")]
    public void ProjectsPageShown(string kind, long elapsed_ms)
    {
        if (IsEnabled()) WriteEvent(EvtProjectsPageShown, kind, elapsed_ms);
    }

    [Event(EvtProjectsPageFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "A page failed to show; the window shows a message in its place\nkind={0} | ex_type={1}")]
    public void ProjectsPageFailed(string kind, string ex_type)
    {
        if (IsEnabled()) WriteEvent(EvtProjectsPageFailed, kind, ex_type);
    }

    [Event(EvtFolderPickFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The folder picker could not open; no project was added\nex_type={0}")]
    public void FolderPickFailed(string ex_type)
    {
        if (IsEnabled()) WriteEvent(EvtFolderPickFailed, ex_type);
    }
}
