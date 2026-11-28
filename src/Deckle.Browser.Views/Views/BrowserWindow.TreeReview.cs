using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Browser.Views;

// ─── Browser window: what the shell-tree walk reads ──────────────────────────
//
// Instrument only (ShellTreeWalk): the panel's own elements handed to the walk, which
// reads their layout and never sets it, and two entries made as a restored session
// makes them (a title and an address, no web view started), so that a panel can be
// filled with forty lines and twelve tiles without forty pages being loaded.
public sealed partial class BrowserWindow
{
    /// <summary>The panel's root grid.</summary>
    public FrameworkElement PanelRootForReview => PanelRoot;

    /// <summary>The panel's list of tab lines.</summary>
    public ListView TabListForReview => TabList;

    /// <summary>The panel's grid of pinned tiles.</summary>
    public ItemsView PinnedGridForReview => PinnedGrid;

    /// <summary>The media card.</summary>
    public FrameworkElement MediaCardForReview => MediaCard;

    /// <summary>Adds a tab entry as one restored from the session is at startup: its title and address, no
    /// web view until it is first selected. The selection stays where it was. Returns its id.</summary>
    public Guid AddTabEntryForReview(Uri uri, string title)
    {
        Guid? before = _session.SelectedId;
        BrowserItem item = _session.OpenTab(uri.AbsoluteUri);
        item.Title = title;
        if (before is { } keep) _session.Select(keep);
        PanelItem panel = Register(item);
        _syncing++;
        _tabItems.Insert(IndexOfTab(item), panel);
        _syncing--;
        SyncSelectionUi();
        return item.Id;
    }

    /// <summary>The same for a pinned site: a restored entry with its title, no web view started.</summary>
    public Guid AddPinnedEntryTitledForReview(Uri uri, string title)
    {
        Guid? before = _session.SelectedId;
        BrowserItem item = _session.OpenTab(uri.AbsoluteUri);
        item.Title = title;
        _session.Pin(item.Id);
        if (before is { } keep) _session.Select(keep);
        PanelItem panel = Register(item);
        _pinnedItems.Add(panel);
        SyncSelectionUi();
        return item.Id;
    }
}
