using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Folders.Views;

public static class FilesReview
{
    public static async Task ShowDisplayAsync(Window window, FileListDisplay display)
    {
        Find(window).ShowDisplay(display);
        await Task.Delay(300);
    }

    public static async Task SortAndGroupAsync(
        FoldersWindow window, FileSortKey sort, bool descending, FileGrouping group, string firstName, params string[] headers)
    {
        FilesView view = Find(window);
        window.ChooseSortAndGroupForReview(sort, descending, group);
        await Task.Delay(300);
        if (view.FirstNameForReview != firstName)
            throw new InvalidOperationException($"The first file is {view.FirstNameForReview}, not {firstName}, after sorting by {sort}.");
        if (!view.SectionHeadersForReview.SequenceEqual(headers))
            throw new InvalidOperationException(
                $"The sections are [{string.Join(" | ", view.SectionHeadersForReview)}], not [{string.Join(" | ", headers)}].");
        if (headers.Length > 0 && view.CheckHeaderShownForReview() is { } problem)
            throw new InvalidOperationException(problem);
    }

    public static async Task GroupByPropertyAsync(FoldersWindow window, string property, params string[] headers)
    {
        if (!window.GroupPropertiesForReview.Contains(property))
            throw new InvalidOperationException($"The Group menu does not offer {property}.");
        window.ChooseGroupPropertyForReview(PropertyId(property));
        await Task.Delay(300);
        IReadOnlyList<string> held = Find(window).SectionHeadersForReview;
        if (!held.SequenceEqual(headers))
            throw new InvalidOperationException(
                $"Grouped by {property}, the sections are [{string.Join(" | ", held)}], not [{string.Join(" | ", headers)}].");
    }

    public static async Task FilterByLabelAsync(FoldersWindow window, string property, string label, bool shown, int rows)
    {
        if (!window.FilterLabelsForReview.Any(p => p.Property == property && p.Labels.Any(l => l.Label == label)))
            throw new InvalidOperationException($"The Filter does not offer the label {label} under {property}.");
        window.ChooseLabelForReview(PropertyId(property), label, shown);
        await Task.Delay(300);
        RequireRowCount(window, rows);
    }

    private static string PropertyId(string name) =>
        FoldersToolCatalog.ItemProperties.LabelsProperties().FirstOrDefault(p => p.Name == name)?.Id
        ?? throw new InvalidOperationException($"There is no Labels property named {name}.");

    public static async Task ShowRowActionsAsync(Window window, string name)
    {
        if (!Find(window).ShowRowActionsForReview(name))
            throw new InvalidOperationException($"The row {name} is not on screen in the file tool.");
        await Task.Delay(100);
    }

    public static void HideRowActions(Window window) => Find(window).HideRowActionsForReview();

    public static (double Gap, double Padding) RowMenuGap(Window window, string name) =>
        Find(window).RowMenuGapForReview(name)
        ?? throw new InvalidOperationException($"The row {name} has no button of three dots on screen in the file tool.");

    public static IReadOnlyList<string> MenuKeys(Window window, string name) =>
        Find(window).MenuKeysForReview(name)
        ?? throw new InvalidOperationException($"The row {name} is not in the file tool's folder.");

    public static void UseLauncher(Window window, IFileLauncher launcher) => Find(window).LauncherForReview = launcher;

    public static void InvokeMenu(Window window, string name, string key)
    {
        if (!Find(window).InvokeMenuForReview(name, key))
            throw new InvalidOperationException($"The menu of {name} in the file tool has no entry {key}.");
    }

    public static async Task PressKeyAsync(Window window, char key)
    {
        Windows.System.VirtualKey pressed = key switch
        {
            'K' => Windows.System.VirtualKey.K,
            'X' => Windows.System.VirtualKey.X,
            'U' => Windows.System.VirtualKey.U,
            '\r' => Windows.System.VirtualKey.Enter,
            _ => throw new ArgumentException($"The self-check does not press {key}.", nameof(key)),
        };
        if (!Find(window).PressKeyForReview(pressed))
            throw new InvalidOperationException($"The file tool did not take the key {(key == '\r' ? "Enter" : key)} on its selection.");
        await Task.Delay(200);
    }

    public static IReadOnlyList<string> SelectedNames(Window window) => Find(window).SelectedNamesForReview;

    public static Task PressDeleteAsync(Window window, string name) => Find(window).PressDeleteForReviewAsync(name);

    public static async Task MarkAsync(Window window, string name, FileMark mark)
    {
        FilesView view = Find(window);
        if (!view.MarkForReview(name, mark))
            throw new InvalidOperationException($"The row {name} is not in the file tool's folder.");
        await Task.Delay(200);
        if (view.CheckMarkWordForReview(name, mark) is { } problem)
            throw new InvalidOperationException(problem);
    }

    public static async Task RequireMarkWordAsync(Window window, string name, FileMark mark)
    {
        FilesView view = Find(window);
        string? problem = null;
        for (int attempt = 0; attempt < 20; attempt++)
        {
            await Task.Delay(150);
            problem = view.CheckMarkWordForReview(name, mark);
            if (problem is null) return;
        }
        throw new InvalidOperationException(problem);
    }

    public static async Task SelectAsync(Window window, params string[] names)
    {
        if (!Find(window).SelectForReview(names))
            throw new InvalidOperationException($"One of {string.Join(", ", names)} is not in the file tool's folder.");
        await Task.Delay(200);
    }

    public static async Task SingleClickOpensAsync(FoldersWindow window, string name)
    {
        FilesView view = Find(window);
        view.SingleClickForReview = true;
        try
        {
            if (!view.ClickItemForReview(name))
                throw new InvalidOperationException($"The item {name} is not on screen in the file tool.");
            await Task.Delay(500);
        }
        finally
        {
            view.SingleClickForReview = null;
        }
        if (window.CurrentFolderNameForReview != name)
            throw new InvalidOperationException($"One click on {name} did not open it.");
    }

    public static async Task<IReadOnlyList<(string Current, string New)>> RenameByDateAsync(Window window, params string[] names) =>
        await Find(window).RenameByDateForReviewAsync(names, TimeSpan.FromSeconds(10))
            ?? throw new InvalidOperationException("The dialog of Rename by date taken did not open in the file tool.");

    public static async Task TapEmptyAsync(Window window)
    {
        if (!Find(window).TapEmptyForReview())
            throw new InvalidOperationException("A click on the empty part of the file tool left its selection as it was.");
        await Task.Delay(200);
    }

    public static void RequireRowCount(Window window, int count)
    {
        int held = Find(window).RowCountForReview;
        if (held != count)
            throw new InvalidOperationException($"The file tool holds {held} rows after entering a folder with {count}.");
    }

    public static async Task RequireNameToolTipAsync(Window window, string name)
    {
        await Task.Delay(200);
        if (Find(window).CheckNameToolTipForReview(name) is { } problem)
            throw new InvalidOperationException(problem);
    }

    public static async Task RequirePreviewsAsync(Window window, params string[] names)
    {
        FilesView view = Find(window);
        for (int attempt = 0; attempt < 40; attempt++)
        {
            if (view.MissingPreviewsForReview(names) is []) return;
            await Task.Delay(150);
        }
        throw new InvalidOperationException(
            $"No preview on the gallery tile of {string.Join(", ", view.MissingPreviewsForReview(names))}.");
    }

    public static void RequireFolderSize(Window window, string name, bool known)
    {
        string? size = Find(window).SizeTextForReview(name);
        if (size is null) throw new InvalidOperationException($"The file tool has no row {name}.");
        if (known && size.Length == 0) throw new InvalidOperationException($"The file tool shows no size for {name}, which Sizes measured in this session.");
        if (!known && size.Length != 0) throw new InvalidOperationException($"The file tool shows a size ({size}) for {name}, which was never measured.");
    }

    public static void RequireCodePreview(Window window, string name, string startsWith)
    {
        (string Text, bool Monospace)? preview = Find(window).TextPreviewForReview(name);
        if (preview is null) throw new InvalidOperationException($"The tile of {name} shows no text.");
        if (!preview.Value.Text.StartsWith(startsWith, StringComparison.Ordinal))
            throw new InvalidOperationException($"The tile of {name} shows \"{preview.Value.Text}\", not a text starting with \"{startsWith}\".");
        if (!preview.Value.Monospace) throw new InvalidOperationException($"The text of the tile of {name} is not in a monospace font.");
    }

    public static async Task RequireLargePicturesAsync(Window window, params string[] names)
    {
        FilesView view = Find(window);
        for (int attempt = 0; attempt < 40; attempt++)
        {
            if (view.MissingLargePicturesForReview(names) is []) return;
            await Task.Delay(150);
        }
        throw new InvalidOperationException(
            $"No picture on the large row of {string.Join(", ", view.MissingLargePicturesForReview(names))}.");
    }

    public static async Task ChooseHideExtensionsAsync(FoldersWindow window, bool hide, params string[] names)
    {
        if (!window.HideExtensionsMenuShownForReview)
            throw new InvalidOperationException("The Hide extensions toggle is not offered in the View menu.");
        window.ChooseHideExtensionsForReview(hide);
        await Task.Delay(300);
        if (window.HideExtensionsTickedForReview != hide)
            throw new InvalidOperationException($"The Hide extensions toggle is {(hide ? "not ticked" : "ticked")}.");
        FilesView view = Find(window);
        foreach (string name in names)
        {
            string expected = hide ? Path.GetFileNameWithoutExtension(name) : name;
            string? drawn = view.GalleryNameForReview(name);
            if (drawn != expected)
                throw new InvalidOperationException($"The tile of {name} draws \"{drawn}\", not \"{expected}\".");
        }
    }

    public static void RequireNoHideExtensionsToggle(FoldersWindow window)
    {
        if (window.HideExtensionsMenuShownForReview)
            throw new InvalidOperationException("The Hide extensions toggle is offered outside the gallery.");
    }

    public static async Task RequireHeaderAfterDetailsAsync(FoldersWindow window)
    {
        string[] expected = [FoldersText.Get("Details_Section"), FoldersText.Get("Map_Header_Section")];
        IReadOnlyList<string> held = [];
        for (int attempt = 0; attempt < 40; attempt++)
        {
            held = window.DetailsSectionTitlesForReview();
            if (held.SequenceEqual(expected)) return;
            await Task.Delay(150);
        }
        throw new InvalidOperationException(
            $"The details of a Markdown file hold [{string.Join(", ", held)}] instead of [{string.Join(", ", expected)}].");
    }

    public static async Task ChooseListPropertyAsync(Window window, string id, bool shown, params string[] headings)
    {
        FilesView view = Find(window);
        view.ChooseListProperty(id, shown);
        await Task.Delay(300);
        RequireHeadings(view, headings);
    }

    public static void RequireListHeadings(Window window, params string[] headings) => RequireHeadings(Find(window), headings);

    private static void RequireHeadings(FilesView view, string[] headings)
    {
        string[] expected = [ListColumn.NameOf(ViewPropertyId.Name), .. headings.Select(ListColumn.NameOf)];
        if (!view.HeadingsShownForReview)
            throw new InvalidOperationException("The list's headings are not shown.");
        if (!view.HeadingsForReview.SequenceEqual(expected))
            throw new InvalidOperationException(
                $"The headings are [{string.Join(" | ", view.HeadingsForReview)}], not [{string.Join(" | ", expected)}].");
    }

    public static async Task RequireCellAsync(Window window, string name, string id)
    {
        FilesView view = Find(window);
        await Task.Delay(200);
        string? value = view.ValueForReview(name, id);
        IReadOnlyList<string>? cells = view.CellTextsForReview(name);
        if (cells is null) throw new InvalidOperationException($"The row {name} is not on screen in the list.");
        if (string.IsNullOrEmpty(value) || !cells.Contains(value))
            throw new InvalidOperationException(
                $"The cells of {name} are [{string.Join(" | ", cells)}], without \"{value}\" of {ListColumn.NameOf(id)}.");
    }

    public static void RequireColumnsMenu(Window window, params string[] ticked)
    {
        var menu = Find(window).ColumnsMenuForReview;
        string[] offered = [.. ViewProperties.Offered(FoldersToolCatalog.ItemProperties).Select(ListColumn.NameOf)];
        if (!menu.Select(i => i.Text).SequenceEqual([ListColumn.NameOf(ViewPropertyId.Name), .. offered]))
            throw new InvalidOperationException($"The headings' menu lists [{string.Join(" | ", menu.Select(i => i.Text))}].");
        if (menu[0] is not { IsChecked: true, IsEnabled: false })
            throw new InvalidOperationException("Name is not ticked and out of reach in the headings' menu.");
        string[] shown = [.. menu.Skip(1).Where(i => i.IsChecked).Select(i => i.Text)];
        string[] wanted = [.. offered.Where(o => ticked.Select(ListColumn.NameOf).Contains(o))];
        if (!shown.SequenceEqual(wanted))
            throw new InvalidOperationException($"The headings' menu ticks [{string.Join(" | ", shown)}], not [{string.Join(" | ", wanted)}].");
    }

    public static void RequireChoiceSaved(PropertyView view)
    {
        string folder = System.IO.Path.GetDirectoryName(FoldersToolCatalog.ViewProperties.FilePath)!;
        string[] saved = [.. new ViewProperties(folder).Of(view)];
        string[] held = [.. FoldersToolCatalog.ViewProperties.Of(view)];
        if (!saved.SequenceEqual(held))
            throw new InvalidOperationException($"The file holds [{string.Join(", ", saved)}] for {view}, not [{string.Join(", ", held)}].");
    }

    public static void RequireHideExtensionsSaved()
    {
        string folder = System.IO.Path.GetDirectoryName(FoldersToolCatalog.ViewProperties.FilePath)!;
        if (new ViewProperties(folder).HideExtensions != FoldersToolCatalog.ViewProperties.HideExtensions)
            throw new InvalidOperationException("The file does not hold the Hide extensions choice that is shown.");
    }

    public static async Task ChooseLargeRowsPropertyAsync(FoldersWindow window, string id, bool shown)
    {
        window.ChooseLargeRowsPropertyForReview(id, shown);
        await Task.Delay(300);
    }

    public static void RequireLargeRowsMenu(FoldersWindow window, bool offered, params string[] ticked)
    {
        if (window.LargeRowsPropertiesMenuShownForReview != offered)
            throw new InvalidOperationException($"The Properties submenu is {(offered ? "missing" : "offered")} in the View menu.");
        if (!offered) return;
        var items = window.LargeRowsPropertiesForReview;
        string[] all = [.. ViewProperties.Offered(FoldersToolCatalog.ItemProperties).Select(ListColumn.NameOf)];
        if (!items.Select(i => i.Text).SequenceEqual(all))
            throw new InvalidOperationException($"The Properties submenu lists [{string.Join(" | ", items.Select(i => i.Text))}].");
        string[] shown = [.. items.Where(i => i.IsChecked).Select(i => i.Text)];
        string[] wanted = [.. all.Where(a => ticked.Select(ListColumn.NameOf).Contains(a))];
        if (!shown.SequenceEqual(wanted))
            throw new InvalidOperationException($"The Properties submenu ticks [{string.Join(" | ", shown)}], not [{string.Join(" | ", wanted)}].");
    }

    public static async Task RequireLargeRowsLineAsync(Window window, string name, params string[] ids)
    {
        FilesView view = Find(window);
        await Task.Delay(200);
        string expected = string.Join(FoldersText.Get("Files_Summary_Separator"),
            ids.Select(i => view.ValueForReview(name, i) ?? "").Where(v => v.Length > 0));
        if (expected.Length == 0) throw new InvalidOperationException($"{name} has no value for the properties asked.");
        if (view.LineForReview(name) is not { } line)
            throw new InvalidOperationException($"The line of {name} is not on screen, or is not \"{expected}\".");
        if (line.Text != expected) throw new InvalidOperationException($"The line of {name} is \"{line.Text}\", not \"{expected}\".");
        if (!line.NoWrap || !line.Ellipsis)
            throw new InvalidOperationException($"The line of {name} wraps or is not cut by an ellipsis.");
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<IFoldersToolHost, TaskCompletionSource> Gates = new();

    internal static Task? GateFor(IFoldersToolHost host) => Gates.TryGetValue(host, out TaskCompletionSource? gate) ? gate.Task : null;

    public static void HoldReading(FoldersWindow window) => Gates.AddOrUpdate(window, new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously));

    public static void ReleaseReading(FoldersWindow window)
    {
        if (Gates.TryGetValue(window, out TaskCompletionSource? gate)) gate.TrySetResult();
        Gates.Remove(window);
    }

    public static string? CheckReadingShownForReview(Window window)
    {
        FilesView view = Find(window);
        ReadingPlaceholder reading = view.ReadingForReview;
        if (!reading.IsShown) return "No grey shape stands in the file tool while its folder is read.";
        if (reading.Display != view.Display) return $"The grey shapes are laid out as {reading.Display}, not as {view.Display}.";
        if (reading.ShapeCountForReview == 0) return "The grey shapes are empty.";
        return view.RowNamesForReview.Count == 0 ? null : "The old rows are still up under the grey shapes.";
    }

    public static string? CheckReadingGoneForReview(Window window) =>
        Find(window).ReadingForReview.IsShown ? "The grey shapes are still up after the rows arrived." : null;

    private static FilesView Find(Window window) =>
        FindIn(window.Content) ?? throw new InvalidOperationException("The file tool is not shown in this window.");

    private static FilesView? FindIn(DependencyObject? element)
    {
        if (element is null) return null;
        if (element is FilesView view) return view;
        if (element is Microsoft.UI.Xaml.Controls.ContentPresenter { Content: FilesView placed }) return placed;
        int count = VisualTreeHelper.GetChildrenCount(element);
        for (int i = 0; i < count; i++)
        {
            if (FindIn(VisualTreeHelper.GetChild(element, i)) is { } found) return found;
        }
        return null;
    }
}
