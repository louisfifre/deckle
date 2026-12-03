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
    }
}
