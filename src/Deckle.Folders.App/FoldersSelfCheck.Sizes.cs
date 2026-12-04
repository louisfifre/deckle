using Deckle.Folders;
using Deckle.Folders.Views;
using Deckle.Core;

namespace Deckle.Folders.App;

// The self-check's walk of the sizes tool, called from WalkFoldersAsync once
// every tool has been photographed. It adds to the sample folder what the
// sizes need (SizesSample: sparse files, so nothing weighs on the disk), then
// photographs the analysis finished, one of the heaviest files selected (12.21),
// and one folder down, which re-roots the report instead of reading the disk
// again.
//
// Then the states no board draws but the spec names (12.23, Open 33): an
// analysis held midway by a gate on two folders of the sample, so some rows
// show their size and the others "…", with the progress bar and Stop; the same
// analysis stopped; Refresh on it, which must measure again; an empty folder;
// a folder the user may not list, made for that one image and removed after.
// Refresh's tooltip is read, not photographed: a tooltip opened on a window
// nobody sees is moved onto a monitor (WindowShortcutBugNotes.md). It goes
// back up last, so the walk goes on where it was.
internal static partial class FoldersSelfCheck
{
    private static readonly TimeSpan SizesPatience = TimeSpan.FromSeconds(30);

    // Leaving Sizes while it measures and coming back to it must follow the
    // same scan, not start another one. The gate holds the scan at a known
    // point; the walk is left as it was found: Sizes shown, gate released, the
    // folder measured whole.
    private static async Task SizesMeasureSurvivesToolSwitchAsync(FoldersWindow window, string sample)
    {
        string[] held = [Path.Combine(sample, "Projets"), Path.Combine(sample, "Musique")];
        SizesReview.Hold(window, folder => held.Contains(folder, FolderPaths.Comparer));
        Task? first = null;
        Task? second = null;
        try
        {
            first = window.RefreshForReviewAsync();
            await SizesReview.WaitUntilHeldAsync(window, SizesPatience);
            object scan = SizesReview.ScanOf(window)
                ?? throw new InvalidOperationException("The sizes tool shows no running scan to leave.");

            await window.ShowToolForReviewAsync("files");
            await first.WaitAsync(SizesPatience);
            // The show that follows the scan waits for it, which the gate holds.
            second = window.ShowToolForReviewAsync("sizes");
            await Task.Delay(500);
            if (!ReferenceEquals(SizesReview.ScanOf(window), scan))
                throw new InvalidOperationException("Coming back to the sizes tool started the measure again instead of following the one the person left.");
        }
        finally
        {
            SizesReview.Release(window);
            if (first is not null) await first.WaitAsync(SizesPatience);
            if (second is not null) await second.WaitAsync(SizesPatience);
        }
        if (!SizesReview.ShowsCompleteReport(window))
            throw new InvalidOperationException("The measure followed across a tool switch did not end in a complete report.");
    }

    private static async Task WalkFoldersSizesAsync(
        FoldersWindow window, string sample, Func<string, Func<Task>?, Task> capture)
    {
        SizesSample.AddTo(sample);
        // Coming back to the tool reuses the report the walk already took; the
        // second show is a Refresh, which measures the sample as it now is.
        await capture("sizes-finished", async () =>
        {
            await window.ShowToolForReviewAsync("sizes");
            await window.ShowToolForReviewAsync("sizes");

            // The list is the file tool's: every loose file of the folder has
            // its own row, no row gathers them, and a folder shows its size
            // and its share once the measure has ended.
            string[] looseFiles = [.. Directory.GetFiles(sample).Select(Path.GetFileName).OfType<string>()];
            if (looseFiles.Length == 0)
                throw new InvalidOperationException("The sample folder holds no loose file to look for in the sizes list.");
            string? rows = SizesReview.CheckRowsForReview(window, [.. looseFiles, "Vidéos"]);
            if (rows is not null) throw new InvalidOperationException(rows);
            string? measured = SizesReview.CheckMeasuredRowForReview(window, "Vidéos");
            if (measured is not null) throw new InvalidOperationException(measured);
        });
        await capture("sizes-heavy", () => window.SelectForReviewAsync(Path.Combine("Vidéos", "Rushes", "C0001.MP4")));
        await capture("sizes-subfolder", () => window.OpenForReviewAsync("Vidéos"));
        await window.OpenForReviewAsync("..");

        // One click on a folder's row enters it, Windows' click mode forced to
        // single for this click only.
        if (!SizesReview.SingleClickRow(window, Path.Combine(sample, "Vidéos")))
            throw new InvalidOperationException("The Vidéos row was not on screen in the sizes tool to click.");
        await Task.Delay(500);
        if (window.CurrentFolderNameForReview != "Vidéos")
            throw new InvalidOperationException("One click on a folder in the sizes tool did not open it.");
        await window.OpenForReviewAsync("..");

        string[] held = [Path.Combine(sample, "Projets"), Path.Combine(sample, "Musique")];
        SizesReview.Hold(window, folder => held.Contains(folder, FolderPaths.Comparer));
        Task? analysis = null;
        try
        {
            await capture("sizes-running", async () =>
            {
                analysis = window.RefreshForReviewAsync();
                await SizesReview.WaitUntilHeldAsync(window, SizesPatience);

                // A folder the measure has not reached shows grey shapes in
                // place of its size and share, and one it has reached shows
                // its size; no row moved to make room.
                string? pending = SizesReview.CheckPendingRowForReview(window, "Projets");
                if (pending is not null) throw new InvalidOperationException(pending);
                string? reached = SizesReview.CheckMeasuredSizeForReview(window, "Vidéos");
                if (reached is not null) throw new InvalidOperationException(reached);
            });
            await capture("sizes-stopped", async () =>
            {
                SizesReview.Stop(window);
                if (analysis is not null) await analysis.WaitAsync(SizesPatience);
            });
        }
        finally
        {
            SizesReview.Release(window);
            if (analysis is not null) await analysis.WaitAsync(SizesPatience);
        }

        await capture("sizes-refreshed", async () =>
        {
            await window.RefreshForReviewAsync();
            if (!SizesReview.ShowsCompleteReport(window))
                throw new InvalidOperationException("Refresh on a stopped analysis did not measure the folder again.");
            string sizesLabel = window.RefreshLabelForReview;
            if (sizesLabel.Split('\n').Length != 2)
                throw new InvalidOperationException($"Refresh's tooltip in the sizes tool does not say when the last analysis ran: \"{sizesLabel}\".");
            await window.ShowToolForReviewAsync("files");
            // A folder the sizes tool measured in this session shows its size
            // in the file tool's Size column too (dictation D4).
            FilesReview.RequireFolderSize(window, "Vidéos", known: true);
            string filesLabel = window.RefreshLabelForReview;
            if (filesLabel == sizesLabel || filesLabel.Contains('\n'))
                throw new InvalidOperationException($"Refresh's tooltip kept the sizes tool's words in the file tool: \"{filesLabel}\".");
            await window.ShowToolForReviewAsync("sizes");
        });

        await SizesMeasureSurvivesToolSwitchAsync(window, sample);

        await capture("sizes-empty",() => window.OpenForReviewAsync(Path.Combine("Projets", SizesSample.EmptyFolder)));
        await window.OpenForReviewAsync(Path.Combine("..", ".."));

        IDisposable? unreadable = null;
        try
        {
            await capture("sizes-unreadable", () =>
            {
                unreadable = SizesSample.AddUnreadableFolder(sample, out string locked);
                return window.OpenForReviewAsync(Path.GetRelativePath(sample, locked));
            });
            await window.OpenForReviewAsync(Path.Combine("..", ".."));
        }
        finally
        {
            unreadable?.Dispose();
        }

        await WalkFoldersSizesGesturesAsync(window, sample);
    }

    // The gestures of Sizes that no image holds (spec, Freeing space 2 to 4),
    // played in the sample's root with the measure ended, through the handlers
    // the clicks and keys reach. Nothing is opened, recycled or moved. Ends at
    // the root in Sizes with nothing selected.
    //
    // The Delete key on a Sizes row is played on a scratch file of its own: the
    // file list Sizes hosts sends the selected rows to the Recycle Bin without
    // asking, as the file tool does (FilesView.Actions.cs), so the step asserts
    // the row left the list and the file left the disk, and nothing else goes.
    private static async Task WalkFoldersSizesGesturesAsync(FoldersWindow window, string sample)
    {
        await window.ShowToolForReviewAsync("sizes");
        if (!SizesReview.ShowsCompleteReport(window)) await window.RefreshForReviewAsync();
        RequireBar(SizesReview.ShowsCompleteReport(window), "The sizes tool had no complete report to play its gestures on.");

        // The heaviest files list opens with the sample's heaviest file and the
        // folder that holds it beneath its name.
        string heaviest = Path.GetFileName(Directory.EnumerateFiles(sample, "*", SearchOption.AllDirectories)
            .OrderByDescending(f => new FileInfo(f).Length).First());
        string heaviestWhere = Path.Combine("Vidéos", "Rushes");
        IReadOnlyList<(string Name, string Where)> listed = SizesReview.Heaviest(window);
        RequireBar(listed.Count > 0 && listed[0] == (heaviest, heaviestWhere),
            $"The heaviest files list opened with {(listed.Count > 0 ? $"{listed[0].Name} in \"{listed[0].Where}\"" : "nothing")}, not {heaviest} in \"{heaviestWhere}\".");

        // The gesture on it shows it in the list: the folder that holds it is
        // selected, since the file is not a row of this folder, and the panel
        // marks the file as picked.
        SizesReview.PickHeaviest(window, 0);
        await Task.Delay(300);
        RequireBar(SizesReview.SelectedNames(window).SequenceEqual(["Vidéos"]),
            $"The gesture on {heaviest} selected [{string.Join(", ", SizesReview.SelectedNames(window))}] in the sizes list, not its folder Vidéos.");
        RequireBar(SizesReview.MarkedHeaviest(window) == heaviest,
            $"The heaviest files list marked {SizesReview.MarkedHeaviest(window) ?? "nothing"} after the gesture on {heaviest}.");

        // In the folder that holds it, the file is a row of the list itself.
        await window.OpenForReviewAsync(heaviestWhere);
        RequireBar(SizesReview.ShowsCompleteReport(window), "The sizes tool did not show a complete report one folder down.");
        listed = SizesReview.Heaviest(window);
        RequireBar(listed.Count > 0 && listed[0] == (heaviest, ""),
            $"In {heaviestWhere} the heaviest files list opened with {(listed.Count > 0 ? listed[0].Name : "nothing")}, not {heaviest} with no folder beneath.");
        SizesReview.PickHeaviest(window, 0);
        await Task.Delay(300);
        RequireBar(SizesReview.SelectedNames(window).SequenceEqual([heaviest]),
            $"The gesture on {heaviest} in its own folder selected [{string.Join(", ", SizesReview.SelectedNames(window))}].");
        await window.OpenForReviewAsync(Path.Combine("..", ".."));

        // The "..." button and the right click open one menu: the keys of a
        // folder's row and of a file's row in Sizes are those of Files.
        string[] rows = ["Vidéos", "notes-2023.zip"];
        var sizesKeys = new List<IReadOnlyList<string>>();
        foreach (string row in rows)
        {
            sizesKeys.Add(SizesReview.MenuKeys(window, row)
                ?? throw new InvalidOperationException($"The sizes list has no row {row} to open a menu on."));
        }
        await window.ShowToolForReviewAsync("files");
        for (int i = 0; i < rows.Length; i++)
        {
            IReadOnlyList<string> filesKeys = FilesReview.MenuKeys(window, rows[i]);
            RequireBar(filesKeys.Count > 0 && filesKeys.SequenceEqual(sizesKeys[i]),
                $"The menu of {rows[i]} in Sizes offered [{string.Join(", ", sizesKeys[i])}], not Files' [{string.Join(", ", filesKeys)}].");
        }
        await window.ShowToolForReviewAsync("sizes");

        // The bar's sort by size, largest first, puts the folders in the order
        // of what the measure found they weigh; then back to the name.
        window.ChooseSortAndGroupForReview(FileSortKey.Size, true, FileGrouping.None);
        await Task.Delay(300);
        IReadOnlyList<string> order = SizesReview.RowNames(window);
        RequireBar(order.Take(3).SequenceEqual(["Vidéos", "Projets", "Musique"]),
            $"Sorting Sizes by size, largest first, began with [{string.Join(", ", order.Take(3))}], not the three heaviest folders.");
        window.ChooseSortAndGroupForReview(FileSortKey.Name, false, FileGrouping.None);
        await Task.Delay(300);

        // "Apply marks…" in the bar of Sizes (spec, "Marking files to keep or
        // delete" 4 and 5): a file marked Delete in its list makes the bar
        // offer it, the summary counts the file, Cancel leaves it on the disk,
        // and the mark cleared takes the button away.
        const string marked = "notes-2023.zip";
        RequireBar(SizesReview.Mark(window, marked, FileMark.Delete), $"The sizes list has no row {marked} to mark.");
        await WalkFoldersApplySummaryAsync(window, "Sizes", 1, new FileInfo(Path.Combine(sample, marked)).Length);
        RequireBar(File.Exists(Path.Combine(sample, marked)), "Cancelling the summary in Sizes removed the marked file.");
        RequireBar(SizesReview.Mark(window, marked, FileMark.None), $"The sizes list has no row {marked} to clear.");
        (bool offered, _) = window.ApplyButtonForReview();
        RequireBar(!offered, "\"Apply marks…\" stayed in the bar with no file marked Delete in Sizes.");

        // Delete on a scratch file's row: gone from the list and from the disk,
        // with no question. The report is measured again with it present, and
        // the selection is cleared by the end of this walk.
        await WalkFoldersDeleteKeyAsync(window, "scratch-delete-sizes.txt", async () =>
        {
            RequireBar(SizesReview.SelectedNames(window).SequenceEqual(["scratch-delete-sizes.txt"]),
                "The scratch file's row was not the one selected in Sizes.");
            await SizesReview.PressDeleteAsync(window, "scratch-delete-sizes.txt");
        });

        // F5 measures again: the report ends complete once more and the time
        // of the last measure moves on.
        DateTimeOffset before = SizesReview.LastRun(window)
            ?? throw new InvalidOperationException("The sizes tool showed no time of the last measure.");
        await Task.Delay(100);
        await window.RefreshForReviewAsync();
        RequireBar(SizesReview.ShowsCompleteReport(window), "F5 in the sizes tool did not end in a complete report.");
        DateTimeOffset after = SizesReview.LastRun(window)
            ?? throw new InvalidOperationException("The sizes tool showed no time of the last measure after F5.");
        RequireBar(after > before, $"F5 in the sizes tool left the time of the last measure at {after:O} (before: {before:O}).");

        await window.ClearSelectionForReviewAsync();
    }
}
