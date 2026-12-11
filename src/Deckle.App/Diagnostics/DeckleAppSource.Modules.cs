using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.App;

public sealed partial class DeckleAppSource
{
    [Event(EvtModuleStarting,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Starting {0}")]
    public void ModuleStarting(string module)
    {
        if (IsEnabled()) WriteEvent(EvtModuleStarting, module);
    }

    [Event(EvtModuleStarted,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Module {0} started")]
    public void ModuleStarted(string module)
    {
        if (IsEnabled()) WriteEvent(EvtModuleStarted, module);
    }

    [Event(EvtModuleSkipped,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Module {0} skipped | reason={1}")]
    public void ModuleSkipped(string module, string reason)
    {
        if (IsEnabled()) WriteEvent(EvtModuleSkipped, module, reason);
    }

    [Event(EvtModuleFailed,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "A module failed to start, so its features are unavailable\nmodule={0} | ex_type={1} | ex_message={2}")]
    public void ModuleFailed(string module, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtModuleFailed, module, ex_type, ex_message);
    }

    [Event(EvtModuleRefused,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "A module declined to start, so its features are unavailable\nmodule={0} | reason={1}")]
    public void ModuleRefused(string module, string reason)
    {
        if (IsEnabled()) WriteEvent(EvtModuleRefused, module, reason);
    }
}
