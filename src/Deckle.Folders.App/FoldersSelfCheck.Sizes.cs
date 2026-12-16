using Deckle.Folders;
using Deckle.Folders.Views;
using Deckle.Core;

namespace Deckle.Folders.App;

internal static partial class FoldersSelfCheck
{
    private static readonly TimeSpan SizesPatience = TimeSpan.FromSeconds(30);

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
        await capture("sizes-finished", async () =>
        {
            await window.ShowToolForReviewAsync("sizes");
            await window.ShowToolForReviewAsync("sizes");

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

    private static async Task WalkFoldersSizesGesturesAsync(FoldersWindow window, string sample)
    {
        await window.ShowToolForReviewAsync("sizes");
        if (!SizesReview.ShowsCompleteReport(window)) await window.RefreshForReviewAsync();
        RequireBar(SizesReview.ShowsCompleteReport(window), "The sizes tool had no complete report to play its gestures on.");

        string heaviest = Path.GetFileName(Directory.EnumerateFiles(sample, "*", SearchOption.AllDirectories)
            .OrderByDescending(f => new FileInfo(f).Length).First());
        string heaviestWhere = Path.Combine("Vidéos", "Rushes");
        IReadOnlyList<(string Name, string Where)> listed = SizesReview.Heaviest(window);
        RequireBar(listed.Count > 0 && listed[0] == (heaviest, heaviestWhere),
            $"The heaviest files list opened with {(listed.Count > 0 ? $"{listed[0].Name} in \"{listed[0].Where}\"" : "nothing")}, not {heaviest} in \"{heaviestWhere}\".");

        SizesReview.PickHeaviest(window, 0);
        await Task.Delay(300);
        RequireBar(SizesReview.SelectedNames(window).SequenceEqual(["Vidéos"]),
            $"The gesture on {heaviest} selected [{string.Join(", ", SizesReview.SelectedNames(window))}] in the sizes list, not its folder Vidéos.");
        RequireBar(SizesReview.MarkedHeaviest(window) == heaviest,
            $"The heaviest files list marked {SizesReview.MarkedHeaviest(window) ?? "nothing"} after the gesture on {heaviest}.");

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

        window.ChooseSortAndGroupForReview(FileSortKey.Size, true, FileGrouping.None);
        await Task.Delay(300);
        IReadOnlyList<string> order = SizesReview.RowNames(window);
        RequireBar(order.Take(3).SequenceEqual(["Vidéos", "Projets", "Musique"]),
            $"Sorting Sizes by size, largest first, began with [{string.Join(", ", order.Take(3))}], not the three heaviest folders.");
        window.ChooseSortAndGroupForReview(FileSortKey.Name, false, FileGrouping.None);
        await Task.Delay(300);

        const string marked = "notes-2023.zip";
        RequireBar(SizesReview.Mark(window, marked, FileMark.Delete), $"The sizes list has no row {marked} to mark.");
        await WalkFoldersApplySummaryAsync(window, "Sizes", 1, new FileInfo(Path.Combine(sample, marked)).Length);
        RequireBar(File.Exists(Path.Combine(sample, marked)), "Cancelling the summary in Sizes removed the marked file.");
        RequireBar(SizesReview.Mark(window, marked, FileMark.None), $"The sizes list has no row {marked} to clear.");
        (bool offered, _) = window.ApplyButtonForReview();
        RequireBar(!offered, "\"Apply marks…\" stayed in the bar with no file marked Delete in Sizes.");

        await WalkFoldersDeleteKeyAsync(window, "scratch-delete-sizes.txt", async () =>
        {
            RequireBar(SizesReview.SelectedNames(window).SequenceEqual(["scratch-delete-sizes.txt"]),
                "The scratch file's row was not the one selected in Sizes.");
            await SizesReview.PressDeleteAsync(window, "scratch-delete-sizes.txt");
        });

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
