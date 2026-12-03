using Microsoft.UI.Xaml;
using Deckle.FolderMap;

namespace Deckle.Folders.Views;

// ── The tool seam ─────────────────────────────────────────────────────────────
//
// A tool is one way of looking at the folder the window stands in (spec,
// Window: "Several tools look at the same folder"). It is four things: a
// name, a glyph, a centre view, and what it puts in the details panel for a
// selection. The window owns everything else: the top row, the place, the
// history, the panel's frame and position ("A tool changes what the panels
// hold, not where they are").
//
// To add or fill a tool: work in its own folder under Tools/, implement
// IFoldersTool and IFoldersToolView there, and keep its one line in
// FoldersToolCatalog. Nothing else in the window changes.
public interface IFoldersTool
{
    // Stable, lowercase, ASCII: what the log and the self-check name it by.
    string Id { get; }

    // What the tool's button shows next to its glyph, and says on hover.
    string Name { get; }

    // A Segoe Fluent Icons code point.
    string Glyph { get; }

    // Called once per window, the first time the tool is shown. The view
    // lives as long as the window, so it may keep what it computed.
    IFoldersToolView CreateView(IFoldersToolHost host);
}

// The centre of the window while the tool is active.
public interface IFoldersToolView
{
    FrameworkElement Content { get; }

    // Shows the folder. The window calls it when the place changes, when the
    // person switches to this tool, and on Refresh (F5), which re-runs the
    // current tool on the current folder (spec, Open 17). The selection is
    // the one the window keeps across tools, or null.
    //
    // Runs on the UI thread; work that touches the disk goes off it. The
    // token is cancelled when a newer call supersedes this one. To change the
    // details panel, call IFoldersToolHost.Select.
    Task ShowAsync(FolderPlace place, string? selection, CancellationToken cancellation);

    // The window put another tool's view in the centre in place of this one.
    // Synchronous, so a view need not read it from Unloaded, which arrives
    // late after a quick switch. Most views have nothing to do.
    void Left() { }
}

// What the window offers a tool.
public interface IFoldersToolHost
{
    // Goes into a folder of the current added folder, as a double-click on a
    // folder does. Recorded in Back and Forward.
    void Open(FolderPlace place);

    // The selection changed. The path is kept when the person switches tool
    // (spec: the selection stays); details is what the panel holds for it,
    // and null means the tool has nothing to show for this selection. The
    // window decides whether the panel shows at all (the person's toggle, a
    // folder on show), so a click selects and hands over its details without
    // opening the panel, and never opens the item (spec, Behaviours).
    void Select(string? path, UIElement? details);

    // Map hands the window the inventory it has built of a folder, so the
    // details of a file in any tool can say what cites it. One is kept, the
    // last built.
    void RememberMap(MapInventory map);

    // The inventory Map has already built of this folder in this window, or
    // null. It never starts a scan: a tool that has none shows no "Cited by".
    MapInventory? RememberedMap(string folder);

    // Maps a path and a pixel size to the icon a list shows for it, or null
    // for the neutral glyph.
    IFileIconProvider Icons { get; }

    // What the Refresh button says on hover and to a screen reader while this
    // tool is active: what Refresh does here, and a second line beneath, or
    // null for the window's own "Refresh (F5)". A tool that never calls it
    // keeps the window's; the window puts its own back each time it shows a
    // tool, so a tool sets it again from ShowAsync.
    void SetRefreshLabel(string? label, string? detail = null);
}
