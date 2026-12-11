using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Folders.Views;

public static class PhotosReview
{
    public static Task MarkAsync(Window window, IEnumerable<string> names, FileMark mark)
    {
        PhotosView view = Find(window);
        HashSet<string> wanted = new(names, StringComparer.OrdinalIgnoreCase);
        return view.SetMarkForReview([.. view.Tiles.Where(t => wanted.Contains(t.Name))], mark);
    }

    public static IReadOnlyList<string> ShownNames(Window window) => [.. Find(window).Tiles.Select(t => t.Name)];

    public static IReadOnlyList<string> SectionHeaders(Window window) => Find(window).SectionHeadersForReview;

    public static bool LargePlayerLoaded(Window window) => Find(window).LargePlayerLoadedForReview;

    public static bool LargePlayerEmpty(Window window) => Find(window).LargePlayerEmptyForReview;

    public static int AllCount(Window window) => Find(window).AllCountForReview;

    public static string Counters(Window window) => Find(window).CountersForReview;

    public static double ContentTop(Window window) => Find(window).ContentTopForReview;

    public static bool CountersTrimmed(Window window) => Find(window).CountersTrimmedForReview;

    public static async Task<string?> MoveLargeAsync(Window window, int step)
    {
        string? shown = Find(window).MoveLargeForReview(step);
        await Task.Delay(100);
        return shown;
    }

    public static Task DamageMarksFileAsync(Window window) => Find(window).DamageMarksFileForReviewAsync();

    public static Task ShowAgainAsync(Window window) => Find(window).ShowAgainForReview();

    public static async Task ShowLargeAsync(Window window, string name)
    {
        PhotosView view = Find(window);
        view.OpenLargeForReview(name);
        await Task.Delay(100);
    }

    public static async Task<string?> ClickStripAsync(Window window, string name)
    {
        PhotosView view = Find(window);
        if (!view.ClickStripForReview(name))
            throw new InvalidOperationException($"No photo {name} in the strip of the large photo.");
        await Task.Delay(150);
        return view.LargeNameForReview;
    }

    public static async Task<FileMark> PressLargeMarkAsync(Window window, FileMark mark)
    {
        PhotosView view = Find(window);
        view.PressLargeMarkForReview(mark);
        await Task.Delay(150);
        return view.LargeMarkForReview;
    }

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

    public static async Task<IReadOnlyList<string>> SelectAsync(Window window, params string[] names)
    {
        PhotosView view = Find(window);
        if (!view.SelectForReview(names))
            throw new InvalidOperationException($"One of {string.Join(", ", names)} is not in the photo tool.");
        await Task.Delay(300);
        return view.SelectedNamesForReview;
    }

    public static IReadOnlyList<string> SelectedNames(Window window) => Find(window).SelectedNamesForReview;

    public static string? LargeName(Window window) => Find(window).LargeNameForReview;

    public static async Task TapEmptyAsync(Window window)
    {
        if (!Find(window).TapEmptyForReview())
            throw new InvalidOperationException("A click on the empty part of the photo tool left its selection as it was.");
        await Task.Delay(200);
    }

    public static async Task<(FileListDisplay Display, bool Visible, bool HeadingShown, IReadOnlyList<string> Headings, int Items)>
        ChooseDisplayAsync(FoldersWindow window, FileListDisplay display)
    {
        window.ChooseDisplayForReview(display);
        await Task.Delay(500);
        return Find(window).DisplayForReview();
    }

    public static (FileListDisplay Display, bool Visible, bool HeadingShown, IReadOnlyList<string> Headings, int Items)
        DisplayState(Window window) => Find(window).DisplayForReview();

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

    public static async Task<IReadOnlyList<(string Current, string New)>> RenameByDateAsync(Window window, params string[] names) =>
        await Find(window).RenameByDateForReviewAsync(names, TimeSpan.FromSeconds(10))
            ?? throw new InvalidOperationException("The dialog of Rename by date taken did not open in the photo tool.");

    public static async Task DescribeSelectedAsync(Window window)
    {
        (PhotoDescriptions descriptions, PhotoFile photo) = Selected(window);
        _ = descriptions.DescribeAsync(photo);
        await Task.Delay(100);
    }

    public static void StopSelected(Window window)
    {
        (PhotoDescriptions descriptions, PhotoFile photo) = Selected(window);
        descriptions.Stop(photo);
    }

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

    public static Task DescribeFolderAsync(Window window) => Find(window).DescribeFolderAsync();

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
        if (element is Microsoft.UI.Xaml.Controls.ContentPresenter { Content: PhotosView placed }) return placed;
        int count = VisualTreeHelper.GetChildrenCount(element);
        for (int i = 0; i < count; i++)
        {
            if (FindIn(VisualTreeHelper.GetChild(element, i)) is { } found) return found;
        }
        return null;
    }
}
