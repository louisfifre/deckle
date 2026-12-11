using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Lighting.Ambient;

public sealed partial class DeckleAmbientSource
{
    [Event(EvtCaptureRateChosen,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Ambient capture rate chosen")]
    public void CaptureRateChosen(string work_id, int target_hz)
    {
        if (IsEnabled())
            WriteEvent(EvtCaptureRateChosen, work_id, target_hz);
    }
}
