using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Folders;

// The properties' events: EventIds 160-163 are this block's. A line carries
// error kinds and counts, never an item's path, a label or a value, nor the
// name a person gave a property: these are personal data, and the log travels.
public sealed partial class DeckleFoldersSource
{
    public const int EvtItemPropertiesLoadFailed = 160;
    public const int EvtItemPropertiesSaveFailed = 161;
    public const int EvtItemPropertyCreated      = 162;

    [Event(EvtItemPropertiesLoadFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The properties file could not be read; it was set aside and the properties start empty\nex_type={0}")]
    public void ItemPropertiesLoadFailed(string ex_type)
    {
        if (IsEnabled()) WriteEvent(EvtItemPropertiesLoadFailed, ex_type);
    }

    [Event(EvtItemPropertiesSaveFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The properties file could not be saved; changes hold until the window closes\nex_type={0}")]
    public void ItemPropertiesSaveFailed(string ex_type)
    {
        if (IsEnabled()) WriteEvent(EvtItemPropertiesSaveFailed, ex_type);
    }

    // A property of the person's own was created; the count is of such
    // properties after it.
    [Event(EvtItemPropertyCreated,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "A property was created")]
    public void ItemPropertyCreated(int user_properties)
    {
        if (IsEnabled()) WriteEvent(EvtItemPropertyCreated, user_properties);
    }
}
