using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.App;

public sealed partial class DeckleAppSource
{
    [Event(EvtAnytypeRuntimeEnded,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "The Anytype runtime ended")]
    public void AnytypeRuntimeEnded(string outcome, string reason, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtAnytypeRuntimeEnded, outcome, reason, ex_type, ex_message);
    }

    [Event(EvtAnytypeRuntimeFailed,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "The Anytype runtime failed, so the Anytype tools are unavailable until Deckle restarts\nreason={0} | ex_type={1} | ex_message={2}")]
    public void AnytypeRuntimeFailed(string reason, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtAnytypeRuntimeFailed, reason, ex_type, ex_message);
    }
}
