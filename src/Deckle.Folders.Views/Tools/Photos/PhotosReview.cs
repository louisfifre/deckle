using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Folders.Views;

// What the self-check drives to photograph the photo tool in its states: the
// marks set, a photo seen large, the summary of the application open. Each
// step takes the path a gesture takes. The view is found in the window's
// tree, so the window itself needs no hook for one tool.
//
// The summary is opened and closed, never answered: the self-check never
// sends a file to the Recycle Bin.
public static class PhotosReview
{
    // Sets the mark of the named photos as K or X would on a selection, and
    // waits for the store to hold it.
    public static Task MarkAsync(Window window, IEnumerable<string> names, FileMark mark)
    {
        PhotosView view = Find(window);
        HashSet<string> wanted = new(names, StringComparer.OrdinalIgnoreCase);
        return view.SetMarkForReview([.. view.Tiles.Where(t => wanted.Contains(t.Name))], mark);
    }

    // The names of the photos the gallery shows now, in its order: what the
    // bar's sort and filters left.
    public static IReadOnlyList<string> ShownNames(Window window) => [.. Find(window).Tiles.Select(t => t.Name)];

    // The headers of the gallery's sections, top to bottom ("Keep · 7").
    public static IReadOnlyList<string> SectionHeaders(Window window) => Find(window).SectionHeadersForReview;

    // Whether the large view holds a player with a video set; whether it holds none.
    public static bool LargePlayerLoaded(Window window) => Find(window).LargePlayerLoadedForReview;

    public static bool LargePlayerEmpty(Window window) => Find(window).LargePlayerEmptyForReview;

    // How many photos the folder holds, whatever the filters hide.
    public static int AllCount(Window window) => Find(window).AllCountForReview;

    // The counters as one line ("7 of 16 shown · 0 unmarked · 7 to keep ...").
    public static string Counters(Window window) => Find(window).CountersForReview;

    public static double ContentTop(Window window) => Find(window).ContentTopForReview;

    public static bool CountersTrimmed(Window window) => Find(window).CountersTrimmedForReview;

    // The side button or the arrow key of that step on the large photo;
    // returns the name of the photo shown after it.
    public static async Task<string?> MoveLargeAsync(Window window, int step)
    {
        string? shown = Find(window).MoveLargeForReview(step);
        await Task.Delay(100);
        return shown;
    }

    // The folder's marks file broken and the folder shown again: the bar that
    // says the marks could not be read.
    public static Task DamageMarksFileAsync(Window window) => Find(window).DamageMarksFileForReviewAsync();

    // The folder shown again from its marks file, as a new visit would.
    public static Task ShowAgainAsync(Window window) => Find(window).ShowAgainForReview();

    public static async Task ShowLargeAsync(Window window, string name)
    {
        PhotosView view = Find(window);
        view.OpenLargeForReview(name);
        await Task.Delay(100);
    }

    // A click on the strip's thumbnail of the named photo, then the photo shown
    // large as it stands.
    public static async Task<string?> ClickStripAsync(Window window, string name)
    {
        PhotosView view = Find(window);
        if (!view.ClickStripForReview(name))
            throw new InvalidOperationException($"No photo {name} in the strip of the large photo.");
        await Task.Delay(150);
        return view.LargeNameForReview;
    }

    // Keep or Delete above the large photo; returns the mark the photo carries.
    public static async Task<FileMark> PressLargeMarkAsync(Window window, FileMark mark)
    {
        PhotosView view = Find(window);
        view.PressLargeMarkForReview(mark);
        await Task.Delay(150);
        return view.LargeMarkForReview;
    }

    // Whether the named video's tile shows its play sign, in the gallery or
    // (once seen large) in the strip beneath the large view.
    // The tile is scrolled into view and given up to two seconds to be realized.
    public static async Task<bool> PlaySignShownAsync(Window window, string name, bool inStrip = false)
    {
        PhotosView view = Find(window);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (!view.PlaySignShownForReview(name, inStrip))
        {
            if (clock.Elapsed > TimeSpan.FromSeconds(2)) return false;
            await Task.Delay(100);
        }
        return true;
    }

    // Whether the named tile of the gallery shows the sign of that mark (none:
    // no sign), given up to two seconds to be realized and to read the store.
    public static async Task<bool> MarkSignShownAsync(Window window, string name, FileMark mark)
    {
        PhotosView view = Find(window);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (!view.MarkSignShownForReview(name, mark))
        {
            if (clock.Elapsed > TimeSpan.FromSeconds(2)) return false;
            await Task.Delay(100);
        }
        return true;
    }

    // One plain click on that tile with Windows' click mode forced to single,
    // through the handler a click takes. Throws when the photo is not on screen,
    // or when the large view did not open on it, so the image fails.
    public static async Task SingleClickOpensAsync(Window window, string name)
    {
        PhotosView view = Find(window);
        view.SingleClickForReview = true;
        try
        {
            if (!view.ClickTileForReview(name))
                throw new InvalidOperationException($"The photo {name} is not on screen in the photo tool.");
            await Task.Delay(300);
        }
        finally
        {
            view.SingleClickForReview = null;
        }
        if (view.LargeNameForReview != name)
            throw new InvalidOperationException($"One click on {name} showed {view.LargeNameForReview ?? "nothing"} large, not {name}.");
    }

    // Several photos selected as Ctrl+click on each selects them, without the
    // large view opening; returns the names selected.
    public static async Task<IReadOnlyList<string>> SelectAsync(Window window, params string[] names)
    {
        PhotosView view = Find(window);
        if (!view.SelectForReview(names))
            throw new InvalidOperationException($"One of {string.Join(", ", names)} is not in the photo tool.");
        await Task.Delay(300);
        return view.SelectedNamesForReview;
    }

    public static IReadOnlyList<string> SelectedNames(Window window) => Find(window).SelectedNamesForReview;

    // The name of the photo seen large now, null when none is.
    public static string? LargeName(Window window) => Find(window).LargeNameForReview;

    // A click on the empty part of the photo tool, which clears the selection.
    // Throws when nothing was selected or something stays.
    public static async Task TapEmptyAsync(Window window)
    {
        if (!Find(window).TapEmptyForReview())
            throw new InvalidOperationException("A click on the empty part of the photo tool left its selection as it was.");
        await Task.Delay(200);
    }

    // The bar's View chosen as a click on its menu does (through the bar), then
    // the display Media shows: its kind, whether its control is on screen, its
    // headings and the number of items it holds.
    public static async Task<(FileListDisplay Display, bool Visible, bool HeadingShown, IReadOnlyList<string> Headings, int Items)>
        ChooseDisplayAsync(FoldersWindow window, FileListDisplay display)
    {
        window.ChooseDisplayForReview(display);
        await Task.Delay(500);
        return Find(window).DisplayForReview();
    }

    // The display Media shows now, without choosing any.
    public static (FileListDisplay Display, bool Visible, bool HeadingShown, IReadOnlyList<string> Headings, int Items)
        DisplayState(Window window) => Find(window).DisplayForReview();

    // Whether the named photo's row shows its name, given up to two seconds to be realized.
    public static async Task<bool> RowShownAsync(Window window, string name)
    {
        PhotosView view = Find(window);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (!view.RowShownForReview(name))
        {
            if (clock.Elapsed > TimeSpan.FromSeconds(2)) return false;
            await Task.Delay(100);
        }
        return true;
    }

    public static void LeaveLarge(Window window) => Find(window).LeaveLargeForReview();

    // "Rename by date taken…" on those photos through the menu's handler: the
    // dialog's lines as it drew them, the dialog then cancelled so nothing
    // moves. Throws when the dialog did not open.
    public static async Task<IReadOnlyList<(string Current, string New)>> RenameByDateAsync(Window window, params string[] names) =>
        await Find(window).RenameByDateForReviewAsync(names, TimeSpan.FromSeconds(10))
            ?? throw new InvalidOperationException("The dialog of Rename by date taken did not open in the photo tool.");

    // ── Descriptions ──────────────────────────────────────────────────────
    //
    // The panel's buttons and the folder command, on the selected photo and
    // the folder shown. The self-check gives the app a model of its own that
    // answers what the walk wants and never reaches a server.

    // "Describe this photo" on the selected photo; returns once its panel
    // reads "Describing…" or the description has ended.
    public static async Task DescribeSelectedAsync(Window window)
    {
        (PhotoDescriptions descriptions, PhotoFile photo) = Selected(window);
        _ = descriptions.DescribeAsync(photo);
        await Task.Delay(100);
    }

    // "Stop" in the selected photo's panel.
    public static void StopSelected(Window window)
    {
        (PhotoDescriptions descriptions, PhotoFile photo) = Selected(window);
        descriptions.Stop(photo);
    }

    // Waits until the selected photo's description is no longer under way;
    // throws past the timeout, so the image that should show it fails.
    public static async Task WaitForSelectedAsync(Window window, TimeSpan timeout)
    {
        (PhotoDescriptions descriptions, PhotoFile photo) = Selected(window);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (descriptions.StateOf(photo).InProgress)
        {
            if (clock.Elapsed > timeout) throw new TimeoutException("The photo's description did not end.");
            await Task.Delay(50);
        }
        await Task.Delay(100);
    }

    // "Describe the folder"; returns once the run is under way.
    public static Task DescribeFolderAsync(Window window) => Find(window).DescribeFolderAsync();

    // Waits until the folder's run has described at least that many photos.
    public static async Task WaitForFolderAsync(Window window, Func<PhotoDescriptionRun?, bool> reached, TimeSpan timeout)
    {
        PhotosView view = Find(window);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (!reached(view.CurrentRunForReview))
        {
            if (clock.Elapsed > timeout) throw new TimeoutException("The folder's description did not reach the state.");
            await Task.Delay(50);
        }
        await Task.Delay(150);
    }

    // "Stop describing the folder" beside the folder's progress bar.
    public static void StopFolder(Window window) => Find(window).StopFolderForReview();

    private static (PhotoDescriptions, PhotoFile) Selected(Window window)
    {
        PhotosView view = Find(window);
        PhotoDescriptions descriptions = view.DescriptionsForReview
            ?? throw new InvalidOperationException("The app has no model to describe photos.");
        PhotoFile photo = view.SelectedPhotoForReview
            ?? throw new InvalidOperationException("No single photo is selected.");
        return (descriptions, photo);
    }

    private static PhotosView Find(Window window) =>
        FindIn(window.Content) ?? throw new InvalidOperationException("The photo tool is not shown in this window.");

    private static PhotosView? FindIn(DependencyObject? element)
    {
        if (element is null) return null;
        if (element is PhotosView view) return view;
        // A view just placed in the window's centre is its ContentPresenter's
        // content before the next layout makes it a visual child.
        if (element is Microsoft.UI.Xaml.Controls.ContentPresenter { Content: PhotosView placed }) return placed;
        int count = VisualTreeHelper.GetChildrenCount(element);
        for (int i = 0; i < count; i++)
        {
            if (FindIn(VisualTreeHelper.GetChild(element, i)) is { } found) return found;
        }
        return null;
    }
}
