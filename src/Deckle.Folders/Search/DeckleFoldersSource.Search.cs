using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Folders;

public sealed partial class DeckleFoldersSource
{
    public const int EvtSearchRouted              = 80;
    public const int EvtCommandPaletteProbeFailed = 81;
    public const int EvtPowerToysPageOpened       = 82;
    public const int EvtPowerToysPageNotOpened    = 83;

    [Event(EvtSearchRouted,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "route={0}")]
    public void SearchRouted(string route)
    {
        if (IsEnabled()) WriteEvent(EvtSearchRouted, route);
    }

    [Event(EvtCommandPaletteProbeFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "Whether Command Palette is installed could not be read; search offers to install PowerToys\nex_type={0}")]
    public void CommandPaletteProbeFailed(string ex_type)
    {
        if (IsEnabled()) WriteEvent(EvtCommandPaletteProbeFailed, ex_type);
    }

    [Event(EvtPowerToysPageOpened,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "page={0}")]
    public void PowerToysPageOpened(string page)
    {
        if (IsEnabled()) WriteEvent(EvtPowerToysPageOpened, page);
    }

    [Event(EvtPowerToysPageNotOpened,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "PowerToys' page could not be opened; nothing else happens\npage={0} | ex_type={1}")]
    public void PowerToysPageNotOpened(string page, string ex_type)
    {
        if (IsEnabled()) WriteEvent(EvtPowerToysPageNotOpened, page, ex_type);
    }
}
