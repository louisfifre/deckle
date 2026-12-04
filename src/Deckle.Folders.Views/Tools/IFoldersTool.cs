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
// hold, not where they are"), and the content bar at the top of the centre
// (spec, Moving among folders 7).
//
// The content bar is one, the same in every tool: View, Sort, Filter and Group,
// in this order, on the left, and a slot on its right. The window keeps the
// choices for its life, so they stay from one folder and one tool to the next;
// a tool reads them (IFoldersToolHost.ViewOptions, .Display), is told when
// they change (IFoldersToolView.ViewOptionsChanged, .DisplayChosen) and
// applies the ones it can. A choice a tool cannot honour is ignored by it: the
// drop-down stays shown and enabled, as in every other tool. A tool puts its
// own commands in the slot with IFoldersToolHost.SetBarCommands, from
// ShowAsync; the window empties the slot when another tool takes the centre.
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

    // The bar's sort, grouping or filters changed while this view is in the
    // centre. The view applies the choices it honours to the items it shows.
    // A view reads the current ones from IFoldersToolHost.ViewOptions when it
    // shows a folder. UI thread. Most views have nothing to do.
    void ViewOptionsChanged(FolderViewOptions options) { }

    // The person chose a display in the bar's View menu while this view is in
    // the centre. A view with one display only ignores it.
    void DisplayChosen(FileListDisplay display) { }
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

    // What the content bar holds now: the sort, the grouping and the filters,
    // kept by the window from one folder and one tool to the next.
    FolderViewOptions ViewOptions { get; }

    // Whether the window's grey shapes of a folder being read were already on
    // screen when the tool was given the centre: the tool's own then show at
    // once, so the shapes do not vanish for the delay (spec, Window 9).
    bool ReadingShownBefore => false;

    // The display the bar's View menu shows now.
    FileListDisplay Display { get; }

    // The tool moved to this display by itself (it was chosen in another tool
    // while this one was away): the bar says it, and the tool is not told.
    void SetDisplayShown(FileListDisplay display);

    // The tool shows one display by its nature (Sizes and Map show a list):
    // the bar's View button stays in its place but is disabled, and says in its
    // tooltip why. Null gives it back. The window clears it when another tool
    // takes the centre, so a tool sets it again from ShowAsync.
    void LockView(string? tooltip) { }

    // Whether the person chose the View themselves, as opposed to the one the
    // bar starts with: a tool whose own display is not the bar's first one (the
    // gallery of Media) may then show its own until the person chooses.
    bool DisplayChosenByPerson => true;

    // What the Filter drop-down offers for the folder shown: the families of
    // files the tool holds (it offers these only; none leaves the file-type
    // choices disabled), and how many files the filters hide, which its
    // button says. The window clears both when another tool takes the centre.
    // The labels the files carry, per Labels property (null: none), are what
    // the Filter offers under its property submenus.
    void SetFilterState(IReadOnlyList<MapFileFamily> familiesPresent, int hidden,
        IReadOnlyDictionary<string, IReadOnlyList<string>>? labelsPresent = null);

    // The tool's own commands, in the slot on the right of the bar, or null
    // for none. Called from ShowAsync, since the window empties the slot
    // each time another tool takes the centre. The same element may be given
    // again; it must not stay in the tool's own tree.
    void SetBarCommands(UIElement? commands);

    // The files of the view the tool shows, filters applied, so the bar offers
    // "Apply marks…" (spec, "Marking files to keep or delete" 4) while some of
    // them are marked Delete: the folder they lie in, how many carry that mark,
    // and the files, asked for only when the person applies. The files carry
    // their real size, which the confirmation sums. Called again whenever the
    // files shown or their marks change; a tool with no marks, or none shown,
    // never calls it, and the window forgets it when another tool takes the
    // centre. Folders are not files: leave them out.
    void SetMarksInView(string? folder, int deletes, Func<IReadOnlyList<PhotoFile>>? files);

    // True while the window moves the marked files to the Recycle Bin: a tool
    // gives no mark meanwhile, or the plan the person confirmed would change.
    bool ApplyingMarks { get; }
}
