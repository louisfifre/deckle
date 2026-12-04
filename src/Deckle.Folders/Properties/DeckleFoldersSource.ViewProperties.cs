using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Folders;

// The view properties' events: EventIds 164-166 are this block's. A line
// carries error kinds, never an id the person chose.
public sealed partial class DeckleFoldersSource
{
    public const int EvtViewPropertiesDefaulted    = 164;
    public const int EvtViewPropertiesLoadFailed   = 165;
    public const int EvtViewPropertiesSaveFailed   = 166;

    // No file yet (a first start): the views show their defaults.
    [Event(EvtViewPropertiesDefaulted,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "No view properties file; the views show their default properties")]
    public void ViewPropertiesDefaulted()
    {
        if (IsEnabled()) WriteEvent(EvtViewPropertiesDefaulted);
    }

    [Event(EvtViewPropertiesLoadFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The view properties file could not be read; it was set aside and the views show their default properties\nex_type={0}")]
    public void ViewPropertiesLoadFailed(string ex_type)
    {
        if (IsEnabled()) WriteEvent(EvtViewPropertiesLoadFailed, ex_type);
    }

    [Event(EvtViewPropertiesSaveFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The view properties file could not be saved; the choice holds until the window closes\nex_type={0}")]
    public void ViewPropertiesSaveFailed(string ex_type)
    {
        if (IsEnabled()) WriteEvent(EvtViewPropertiesSaveFailed, ex_type);
    }
}
