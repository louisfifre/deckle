using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.App;

public sealed partial class DeckleAppSource
{
    [Event(EvtAmbientMasterForcedOff,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Ambient master toggle forced OFF at boot")]
    public void AmbientMasterForcedOff(string reason)
    {
        if (IsEnabled()) WriteEvent(EvtAmbientMasterForcedOff, reason);
    }

    [Event(EvtAmbientStartFailed,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "Ambient lighting failed to start and was switched off\nex_type={0} | ex_message={1}")]
    public void AmbientStartFailed(string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtAmbientStartFailed, ex_type, ex_message);
    }
}
