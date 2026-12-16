using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Folders;

public sealed partial class DeckleFoldersSource
{
    public const int EvtAgentCommandRan = 180;
    public const int EvtAgentCommandFailed = 181;

    [Event(EvtAgentCommandRan,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "An agent command ran")]
    public void AgentCommandRan(string command)
    {
        if (IsEnabled()) WriteEvent(EvtAgentCommandRan, command);
    }

    [Event(EvtAgentCommandFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "An agent command did not run\ncommand={0} | reason={1}")]
    public void AgentCommandFailed(string command, string reason)
    {
        if (IsEnabled()) WriteEvent(EvtAgentCommandFailed, command, reason);
    }
}
