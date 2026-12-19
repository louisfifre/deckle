using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.App;

public sealed partial class DeckleAppSource
{
    [Event(EvtAutocorrectUnavailable,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "Autocorrect is on but could not be built, so typing is not corrected\nreason={0}")]
    public void AutocorrectUnavailable(string reason)
    {
        if (IsEnabled()) WriteEvent(EvtAutocorrectUnavailable, reason);
    }

    [Event(EvtAutocorrectFailed,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "Autocorrect failed to start, so typing is not corrected\nphase={0} | ex_type={1} | ex_message={2}")]
    public void AutocorrectFailed(string phase, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtAutocorrectFailed, phase, ex_type, ex_message);
    }

    [Event(EvtAutocorrectAssetSkipped,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "Autocorrect runs without an optional asset\nasset={0} | reason={1}")]
    public void AutocorrectAssetSkipped(string asset, string reason)
    {
        if (IsEnabled()) WriteEvent(EvtAutocorrectAssetSkipped, asset, reason);
    }

    [Event(EvtAutocorrectEnrollmentPromptFailed,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "ex_type={0} | ex_message={1}")]
    public void AutocorrectEnrollmentPromptFailed(string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtAutocorrectEnrollmentPromptFailed, ex_type, ex_message);
    }
}
