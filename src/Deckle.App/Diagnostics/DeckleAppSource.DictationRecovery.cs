using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.App;

public sealed partial class DeckleAppSource
{
    [Event(EvtDictationRecoveryFound,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "A dictation interrupted by an earlier run was found")]
    public void DictationRecoveryFound()
    {
        if (IsEnabled()) WriteEvent(EvtDictationRecoveryFound);
    }

    [Event(EvtDictationRecovered,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "The interrupted dictation was put back on the clipboard")]
    public void DictationRecovered()
    {
        if (IsEnabled()) WriteEvent(EvtDictationRecovered);
    }

    [Event(EvtDictationRecoveredDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "chars={0}")]
    public void DictationRecoveredDetail(int chars)
    {
        if (IsEnabled()) WriteEvent(EvtDictationRecoveredDetail, chars);
    }

    [Event(EvtDictationRecoveryUnreadable,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The interrupted dictation could not be recovered and was discarded\nreason={0} | deleted={1}")]
    public void DictationRecoveryUnreadable(string reason, bool deleted)
    {
        if (IsEnabled()) WriteEvent(EvtDictationRecoveryUnreadable, reason, deleted);
    }

    [Event(EvtDictationRecoveryClipboardFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The interrupted dictation could not be copied to the clipboard and is kept for the next launch\nreason={0} | chars={1}")]
    public void DictationRecoveryClipboardFailed(string reason, int chars)
    {
        if (IsEnabled()) WriteEvent(EvtDictationRecoveryClipboardFailed, reason, chars);
    }

    [Event(EvtDictationRecoveryKept,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The recovered dictation stays on disk and will be restored again at the next launch\nreason={0}")]
    public void DictationRecoveryKept(string reason)
    {
        if (IsEnabled()) WriteEvent(EvtDictationRecoveryKept, reason);
    }
}
