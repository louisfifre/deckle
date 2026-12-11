using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.FolderMap;

[EventSource(Name = "Deckle-FolderMap")]
public sealed class DeckleFolderMapSource : DeckleEventSource
{
    public static readonly DeckleFolderMapSource Log = new();

    private DeckleFolderMapSource() { }

    // Event ids are public in the ETW manifest; never reuse an id after deleting an event
    public const int EvtMapInventoryBuilt      = 1;
    public const int EvtMapInventoryFailed     = 2;
    public const int EvtMapInventoryTruncated  = 3;
    public const int EvtMapInventoryCancelled  = 4;
    public const int EvtMapConfigUnreadable    = 5;
    public const int EvtMapFileUnreadable      = 6;
    public const int EvtMapInventoryStopped    = 7;

    [Event(EvtMapInventoryBuilt,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "items={0} | links={1} | skipped={2} | elapsed_ms={3}")]
    public void MapInventoryBuilt(int items, int links, int skipped, long elapsed_ms)
    {
        if (IsEnabled()) WriteEvent(EvtMapInventoryBuilt, items, links, skipped, elapsed_ms);
    }

    [Event(EvtMapInventoryFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "A folder could not be mapped; the map shows it as unreadable\nreason={0}")]
    public void MapInventoryFailed(string reason)
    {
        if (IsEnabled()) WriteEvent(EvtMapInventoryFailed, reason);
    }

    [Event(EvtMapInventoryTruncated,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "The map reached its entry limit; the inventory is partial\nmax_entries={0}")]
    public void MapInventoryTruncated(int max_entries)
    {
        if (IsEnabled()) WriteEvent(EvtMapInventoryTruncated, max_entries);
    }

    [Event(EvtMapInventoryCancelled,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "elapsed_ms={0}")]
    public void MapInventoryCancelled(long elapsed_ms)
    {
        if (IsEnabled()) WriteEvent(EvtMapInventoryCancelled, elapsed_ms);
    }

    [Event(EvtMapInventoryStopped,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "items={0} | elapsed_ms={1}")]
    public void MapInventoryStopped(long items, long elapsed_ms)
    {
        if (IsEnabled()) WriteEvent(EvtMapInventoryStopped, items, elapsed_ms);
    }

    [Event(EvtMapConfigUnreadable,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "An MCP configuration file could not be read; its servers are left out of the map\nex_type={0}")]
    public void MapConfigUnreadable(string ex_type)
    {
        if (IsEnabled()) WriteEvent(EvtMapConfigUnreadable, ex_type);
    }

    [Event(EvtMapFileUnreadable,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "extension={0} | ex_type={1}")]
    public void MapFileUnreadable(string extension, string ex_type)
    {
        if (IsEnabled()) WriteEvent(EvtMapFileUnreadable, extension, ex_type);
    }
}
