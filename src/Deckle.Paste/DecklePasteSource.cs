using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Paste;

[EventSource(Name = "Deckle-Paste")]
public sealed class DecklePasteSource : DeckleEventSource
{
    public static readonly DecklePasteSource Log = new();

    private DecklePasteSource() { }

    // Event ids are public in the ETW manifest: never reuse one; two [Event] methods sharing an id silence the provider.
    public const int EvtPasteSaved          = 1;
    public const int EvtPasteSavedDetail    = 2;
    public const int EvtPasteSaveFailed     = 3;
    public const int EvtFolderChosen        = 4;
    public const int EvtFolderLoadFailed    = 5;
    public const int EvtFolderSaveFailed    = 6;
    public const int EvtPasteReadFailed     = 7;
    public const int EvtFolderPickerFailed  = 8;
    public const int EvtThumbnailFailed     = 9;

    [Event(EvtPasteSaved,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Push,
           Tags = ObservationTags.Milestone,
           Message = "A paste was saved to the chosen folder")]
    public void PasteSaved(string kind)
    {
        if (IsEnabled()) WriteEvent(EvtPasteSaved, kind);
    }

    [Event(EvtPasteSavedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Push,
           Message = "kind={0} | items={1} | bytes={2} | elapsed_ms={3}")]
    public void PasteSavedDetail(string kind, int items, long bytes, long elapsed_ms)
    {
        if (IsEnabled()) WriteEvent(EvtPasteSavedDetail, kind, items, bytes, elapsed_ms);
    }

    [Event(EvtPasteSaveFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Push,
           Message = "A paste could not be saved; the window shows it failed\nkind={0} | reason={1} | saved={2} | ex_type={3}")]
    public void PasteSaveFailed(string kind, string reason, int saved, string ex_type)
    {
        if (IsEnabled()) WriteEvent(EvtPasteSaveFailed, kind, reason, saved, ex_type);
    }

    [Event(EvtFolderChosen,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "A folder was chosen for pastes")]
    public void FolderChosen()
    {
        if (IsEnabled()) WriteEvent(EvtFolderChosen);
    }

    [Event(EvtFolderLoadFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The paste folder could not be read; the window starts with none\nex_type={0}")]
    public void FolderLoadFailed(string ex_type)
    {
        if (IsEnabled()) WriteEvent(EvtFolderLoadFailed, ex_type);
    }

    [Event(EvtFolderSaveFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The paste folder could not be saved; the choice holds until Deckle quits\nex_type={0}")]
    public void FolderSaveFailed(string ex_type)
    {
        if (IsEnabled()) WriteEvent(EvtFolderSaveFailed, ex_type);
    }

    [Event(EvtPasteReadFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Push,
           Message = "The clipboard gave nothing to save; the window shows the paste failed\nreason={0} | ex_type={1} | hresult={2}")]
    public void PasteReadFailed(string reason, string ex_type, int hresult)
    {
        if (IsEnabled()) WriteEvent(EvtPasteReadFailed, reason, ex_type, hresult);
    }

    [Event(EvtFolderPickerFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The folder picker could not open; the folder stays as it was\nex_type={0} | hresult={1}")]
    public void FolderPickerFailed(string ex_type, int hresult)
    {
        if (IsEnabled()) WriteEvent(EvtFolderPickerFailed, ex_type, hresult);
    }

    [Event(EvtThumbnailFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Push,
           Message = "A pasted image's thumbnail could not be drawn; its row shows an image icon\nex_type={0} | hresult={1}")]
    public void ThumbnailFailed(string ex_type, int hresult)
    {
        if (IsEnabled()) WriteEvent(EvtThumbnailFailed, ex_type, hresult);
    }
}
