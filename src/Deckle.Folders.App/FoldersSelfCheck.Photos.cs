using static Deckle.Hosting.SelfCheck.SelfCheckCapture;
using Deckle.Diagnostics;
using Deckle.Hosting.SelfCheck;
using Deckle.Folders;
using Deckle.Folders.Views;
using Deckle.Core;
using Deckle.Vision;

namespace Deckle.Folders.App;

internal static partial class FoldersSelfCheck
{
    private static readonly string[] SampleKept =
        ["DSC_0201.JPG", "DSC_0202.JPG", "DSC_0204.JPG", "DSC_0206.JPG", "DSC_0207.JPG", "DSC_0209.JPG", "DSC_0210.JPG"];

    private static readonly string[] SampleDeleted = ["DSC_0203.JPG", "DSC_0208.JPG", "DSC_0216.JPG"];

    private static async Task WalkFoldersPhotosAsync(
        SelfCheckReport report, InterfaceCaptureRun run, string outputFolder, Action<string> step,
        FoldersWindow window, string sample, SelfCheckWalkGate gate)
    {
        gate.ThrowIfDone();
        SamplePhotos.Write(Path.Combine(sample, "Photos", "2026"));

        async Task Capture(string state, Func<Task> reach, bool keepPopups = false)
        {
            gate.ThrowIfDone();
            bool photographed = gate.Photographs(state);
            step($"folders/{state}");
            var clock = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                await reach();
                await Task.Delay(400);
            }
            catch (Exception ex)
            {
                report.Surfaces.Add(new SelfCheckSurface("folders", state, null, false, clock.ElapsedMilliseconds, null, 0, 0,
                    "window-capture", Error: $"{ExceptionTypeName.Of(ex)}: {ex.Message}"));
                report.Save(outputFolder);
                return;
            }
            if (!photographed) return;
            (int closed, int left) = keepPopups ? (0, 0) : await CloseTransientPopupsAsync(window);
            report.Surfaces.Add(await CaptureWindowFrameAsync(
                run, window, "folders", state, null, true, clock.ElapsedMilliseconds, closed, left));
            report.Save(outputFolder);
        }

        await Capture("photos-gallery", async () =>
        {
            await window.OpenForReviewAsync("2026");
            await window.OpenForReviewAsync(SamplePhotos.ShootFolder);
            await window.ShowToolForReviewAsync("photos");
            await PhotosReview.MarkAsync(window, SamplePhotos.Names, FileMark.None);
            await Task.Delay(300);
            double top = PhotosReview.ContentTop(window);
            RequireBar(top <= 16, $"The first row of photos starts {top} below the top of Media's view, under a band left empty.");
            RequireBar(!PhotosReview.CountersTrimmed(window), $"Media's counters are cut with an ellipsis: \"{PhotosReview.Counters(window)}\".");
        });

        await WalkFoldersEditMarkInMediaAsync(window);
        await WalkFoldersDetailsPhotoInMediaAsync(window);

        await Capture("photos-selected", () => window.SelectForReviewAsync("DSC_0207.JPG"));

        await Capture("photos-marked", async () =>
        {
            await PhotosReview.MarkAsync(window, SampleKept, FileMark.Keep);
            await PhotosReview.MarkAsync(window, SampleDeleted, FileMark.Delete);
        });

        await Capture("photos-filter-keep", async () =>
        {
            int total = PhotosReview.AllCount(window);
            window.ChooseMarkForReview(FileMark.None, false);
            window.ChooseMarkForReview(FileMark.Delete, false);
            await Task.Delay(300);
            IReadOnlyList<string> shown = PhotosReview.ShownNames(window);
            RequireBar(shown.Count == SampleKept.Length && shown.All(n => SampleKept.Contains(n, StringComparer.OrdinalIgnoreCase)),
                $"Filtering by Keep left the tiles [{string.Join(", ", shown)}], not the {SampleKept.Length} kept photos.");
            string counters = PhotosReview.Counters(window);
            RequireBar(counters.StartsWith($"{SampleKept.Length} of {total}", StringComparison.Ordinal)
                       && counters.Contains($"{SampleKept.Length} to keep") && counters.Contains("0 to delete"),
                $"Filtering by Keep left the counters saying \"{counters}\", not {SampleKept.Length} of {total} with {SampleKept.Length} to keep.");

            await PhotosReview.ShowLargeAsync(window, SampleKept[0]);
            string? next = await PhotosReview.MoveLargeAsync(window, +1);
            RequireBar(next is not null && SampleKept.Contains(next, StringComparer.OrdinalIgnoreCase),
                $"The large view went to {next ?? "no photo"} under a Keep filter, which is not a kept photo.");
            PhotosReview.LeaveLarge(window);
        });
        window.ChooseMarkForReview(FileMark.None, true);
        window.ChooseMarkForReview(FileMark.Delete, true);
        await Task.Delay(200);
        RequireBar(PhotosReview.ShownNames(window).Count == PhotosReview.AllCount(window),
            "Showing every mark again did not bring the hidden photos back.");

        await WalkFoldersMediaArrangementAsync(window, Path.Combine(sample, "Photos", "2026", SamplePhotos.ShootFolder));

        await Capture("photos-large", async () =>
        {
            await PhotosReview.ShowLargeAsync(window, "DSC_0207.JPG");
            await Task.Delay(300);
            RequireBar(!PhotosReview.CountersTrimmed(window), $"Media's counters are cut with an ellipsis beside Apply marks: \"{PhotosReview.Counters(window)}\".");
        });

        await Capture("photos-large-strip", async () =>
        {
            string? shown = await PhotosReview.ClickStripAsync(window, "DSC_0205.JPG");
            if (shown != "DSC_0205.JPG")
                throw new InvalidOperationException($"A click on the strip showed {shown ?? "no photo"}, not DSC_0205.JPG.");
            FileMark marked = await PhotosReview.PressLargeMarkAsync(window, FileMark.Keep);
            if (marked != FileMark.Keep)
                throw new InvalidOperationException($"Keep above the photo left the mark {marked}.");
        });
        FileMark cleared = await PhotosReview.PressLargeMarkAsync(window, FileMark.Keep);
        if (cleared != FileMark.None)
            throw new InvalidOperationException($"Keep pressed again left the mark {cleared}.");
        PhotosReview.LeaveLarge(window);

        await Capture("photos-video", async () =>
        {
            if (!PhotosReview.ShownNames(window).Contains(SamplePhotos.VideoName, StringComparer.OrdinalIgnoreCase))
                throw new InvalidOperationException($"Media does not list the video {SamplePhotos.VideoName}.");
            if (!await PhotosReview.PlaySignShownAsync(window, SamplePhotos.VideoName))
                throw new InvalidOperationException($"The tile of {SamplePhotos.VideoName} shows no play sign in Media.");
            await window.SelectForReviewAsync(SamplePhotos.VideoName);
            await PhotosReview.ShowLargeAsync(window, SamplePhotos.VideoName);
            if (!await PhotosReview.PlaySignShownAsync(window, SamplePhotos.VideoName, inStrip: true))
                throw new InvalidOperationException($"The strip of the large view shows no play sign on {SamplePhotos.VideoName}.");
            RequireBar(PhotosReview.LargePlayerLoaded(window), $"The large view of {SamplePhotos.VideoName} holds no player with the video set.");
        });
        PhotosReview.LeaveLarge(window);
        RequireBar(PhotosReview.LargePlayerEmpty(window), "The player still held the video after the large view was left.");

        await Capture("photos-apply-summary", async () =>
        {
            (bool shown, _) = window.ApplyButtonForReview();
            RequireBar(shown, "The bar did not offer \"Apply marks…\" in Media with photos marked Delete.");
            ApplySummaryReview summary = await window.OpenApplySummaryForReviewAsync()
                ?? throw new InvalidOperationException("The summary of the marks did not open.");
            RequireBar(summary.Files == SampleDeleted.Length,
                $"The summary counted {summary.Files} files in Media, not the {SampleDeleted.Length} marked Delete.");
        }, keepPopups: true);
        window.CloseApplySummaryForReview();
        await Task.Delay(300);

        gate.ThrowIfDone();
        step("folders/photos-rename-by-date");
        RequireRenameDialog(await PhotosReview.RenameByDateAsync(window, "DSC_0201.JPG", "DSC_0202.JPG"), Path.Combine(sample, "Photos", "2026", SamplePhotos.ShootFolder));

        await WalkFoldersPhotoDescriptionsAsync(window, (state, reach) => Capture(state, reach));

        await Capture("photos-marks-damaged", async () =>
        {
            await window.ShowToolForReviewAsync("photos");
            await PhotosReview.DamageMarksFileAsync(window);
        });
        await PhotosReview.MarkAsync(window, SampleKept, FileMark.Keep);
        await PhotosReview.MarkAsync(window, SampleDeleted, FileMark.Delete);
        await PhotosReview.ShowAgainAsync(window);

        await Capture("files-gallery-photos", async () =>
        {
            await window.ShowToolForReviewAsync("files");
            await FilesReview.ShowDisplayAsync(window, FileListDisplay.Gallery);
            await Task.Delay(600);
        });

        await Capture("files-photo-selected", async () =>
        {
            await FilesReview.ShowDisplayAsync(window, FileListDisplay.List);
            await window.SelectForReviewAsync("DSC_0207.JPG");
        });
        await FilesReview.ShowDisplayAsync(window, FileListDisplay.List);

        gate.ThrowIfDone();
        step("folders/files-rename-by-date");
        RequireRenameDialog(await FilesReview.RenameByDateAsync(window, "DSC_0201.JPG", "DSC_0202.JPG"), Path.Combine(sample, "Photos", "2026", SamplePhotos.ShootFolder));

        await WalkFoldersMediaClicksAndViewsAsync(window);
    }

    private static async Task WalkFoldersMediaClicksAndViewsAsync(FoldersWindow window)
    {
        await window.ShowToolForReviewAsync("photos");
        int total = PhotosReview.ShownNames(window).Count;
        RequireBar(PhotosReview.DisplayState(window).Display == FileListDisplay.Gallery,
            "Media did not start on its gallery.");

        await PhotosReview.SingleClickOpensAsync(window, "DSC_0205.JPG");
        PhotosReview.LeaveLarge(window);

        IReadOnlyList<string> two = await PhotosReview.SelectAsync(window, "DSC_0201.JPG", "DSC_0202.JPG");
        RequireBar(two.Count == 2 && PhotosReview.LargeName(window) is null,
            $"Selecting two photos left [{string.Join(", ", two)}] selected, or opened the large view.");
        await PhotosReview.TapEmptyAsync(window);
        RequireBar(PhotosReview.SelectedNames(window).Count == 0, "A click on empty space left photos selected in Media.");

        foreach (FileListDisplay display in new[] { FileListDisplay.List, FileListDisplay.LargeRows })
        {
            var shown = await PhotosReview.ChooseDisplayAsync(window, display);
            RequireBar(shown.Display == display && shown.Visible && shown.Items == total,
                $"Media in {display} showed {shown.Items} rows (visible {shown.Visible}), not the {total} photos and videos.");
            RequireBar(shown.HeadingShown == (display == FileListDisplay.List) && (display != FileListDisplay.List || shown.Headings.Contains("Name")),
                $"Media in {display} showed the headings [{string.Join(", ", shown.Headings)}].");
            RequireBar(await PhotosReview.RowShownAsync(window, "DSC_0205.JPG"), $"The row of DSC_0205.JPG was not shown in Media's {display}.");
            await PhotosReview.SelectAsync(window, "DSC_0201.JPG", "DSC_0202.JPG");
            RequireBar(PhotosReview.SelectedNames(window).Count == 2, $"Two rows selected in Media's {display} did not stay selected.");
            await PhotosReview.TapEmptyAsync(window);
            await PhotosReview.SingleClickOpensAsync(window, "DSC_0205.JPG");
            PhotosReview.LeaveLarge(window);
        }

        var gallery = await PhotosReview.ChooseDisplayAsync(window, FileListDisplay.Gallery);
        RequireBar(gallery.Display == FileListDisplay.Gallery && gallery.Visible && gallery.Items == total,
            "Media's Gallery did not show the tiles again.");

        window.ResetDisplayChoiceForReview();
        await window.ShowToolForReviewAsync("files");
    }

    private static async Task WalkFoldersMediaArrangementAsync(FoldersWindow window, string shoot)
    {
        int total = PhotosReview.AllCount(window);

        window.ChooseSortAndGroupForReview(FileSortKey.Name, true, FileGrouping.None);
        await Task.Delay(300);
        IReadOnlyList<string> names = PhotosReview.ShownNames(window);
        RequireBar(names.Count == total && names.SequenceEqual(names.OrderByDescending(n => n, StringComparer.OrdinalIgnoreCase)),
            $"Sorting Media by name, descending, left the tiles [{string.Join(", ", names)}].");

        window.ChooseSortAndGroupForReview(FileSortKey.Size, true, FileGrouping.None);
        await Task.Delay(300);
        long[] sizes = [.. PhotosReview.ShownNames(window).Select(n => new FileInfo(Path.Combine(shoot, n)).Length)];
        RequireBar(sizes.Length == total && sizes.Zip(sizes.Skip(1)).All(pair => pair.First >= pair.Second),
            $"Sorting Media by size, descending, left a tile heavier than the one before it: [{string.Join(", ", sizes)}].");

        window.ChooseSortAndGroupForReview(FileSortKey.Name, false, FileGrouping.Mark);
        await Task.Delay(300);
        string[] expected = [$"Keep · {SampleKept.Length}", $"Delete · {SampleDeleted.Length}", $"No mark · {total - SampleKept.Length - SampleDeleted.Length}"];
        IReadOnlyList<string> headers = PhotosReview.SectionHeaders(window);
        RequireBar(headers.Order().SequenceEqual(expected.Order()),
            $"Grouping Media by mark showed the sections [{string.Join(", ", headers)}], not [{string.Join(", ", expected)}].");

        window.ChooseSortAndGroupForReview(FileSortKey.Name, false, FileGrouping.None);
        await Task.Delay(300);
        names = PhotosReview.ShownNames(window);
        RequireBar(names.Count == total && names.SequenceEqual(names.OrderBy(n => n, StringComparer.OrdinalIgnoreCase)) && PhotosReview.SectionHeaders(window).Count == 0,
            "Putting Media's sort and grouping back did not restore the gallery's order.");
    }

    private static void RequireRenameDialog(IReadOnlyList<(string Current, string New)> lines, string shoot)
    {
        (string, string)[] expected =
        [
            ("DSC_0201.JPG", "2026-06-14_140507_DSC_0201.JPG"),
            ("DSC_0202.JPG", "2026-06-14_140607_DSC_0202.JPG"),
        ];
        if (!lines.Select(l => (l.Current, l.New)).SequenceEqual(expected))
            throw new InvalidOperationException("The dialog of Rename by date taken listed " + string.Join(", ", lines.Select(l => $"{l.Current} -> {l.New}")) + ".");
        if (expected.Any(e => !File.Exists(Path.Combine(shoot, e.Item1)) || File.Exists(Path.Combine(shoot, e.Item2))))
            throw new InvalidOperationException("Cancelling the dialog of Rename by date taken left the photos renamed.");
    }

    private static readonly ReviewPhotoDescriptionModel ReviewDescriber = new();

    private static void UseReviewPhotoDescriptions()
    {
        FoldersToolCatalog.PhotoDescriptionModel = ReviewDescriber;
        FoldersToolCatalog.PhotoDescriptionReadiness = null;
        string stored = Path.Combine(AppPaths.GetModuleDirectory(FoldersContribution.ModuleId), ItemDescriptionStore.DirectoryName);
        try { if (Directory.Exists(stored)) Directory.Delete(stored, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static async Task WalkFoldersPhotoDescriptionsAsync(
        FoldersWindow window, Func<string, Func<Task>, Task> capture)
    {
        TimeSpan timeout = TimeSpan.FromSeconds(20);

        await capture("photos-description-none", () => window.SelectForReviewAsync("DSC_0205.JPG"));

        await capture("photos-description-progress", async () =>
        {
            ReviewDescriber.Hold();
            await PhotosReview.DescribeSelectedAsync(window);
        });

        await capture("photos-description-written", async () =>
        {
            ReviewDescriber.Answer(_ => ReviewPhotoDescriptionModel.Written());
            await PhotosReview.WaitForSelectedAsync(window, timeout);
            if ((await window.PropertiesTextsForReviewAsync()).Contains("Description"))
                throw new InvalidOperationException("The Properties group shows the description a second time, beside the Description section.");
        });

        await capture("photos-description-failed", async () =>
        {
            ReviewDescriber.Answer(_ => PhotoDescriptionResult.Failed(PhotoDescriptionFailure.ServerUnreachable));
            await window.SelectForReviewAsync("DSC_0211.JPG");
            await PhotosReview.DescribeSelectedAsync(window);
            await PhotosReview.WaitForSelectedAsync(window, timeout);
        });

        await capture("photos-description-stopped", async () =>
        {
            ReviewDescriber.Hold();
            await window.SelectForReviewAsync("DSC_0212.JPG");
            await PhotosReview.DescribeSelectedAsync(window);
            PhotosReview.StopSelected(window);
            await PhotosReview.WaitForSelectedAsync(window, timeout);
        });

        await capture("photos-describe-folder", async () =>
        {
            await window.SelectForReviewAsync("DSC_0205.JPG");
            ReviewDescriber.Answer(n => n < 5 ? ReviewPhotoDescriptionModel.Written() : null);
            await PhotosReview.DescribeFolderAsync(window);
            await PhotosReview.WaitForFolderAsync(window, r => r is { Described: >= 6 }, timeout);
        });

        PhotosReview.StopFolder(window);
        await PhotosReview.WaitForFolderAsync(window, r => r is null, timeout);
        await capture("photos-describe-folder-ended", async () =>
        {
            ReviewDescriber.Answer(n => n == 0
                ? PhotoDescriptionResult.Failed(PhotoDescriptionFailure.Other)
                : ReviewPhotoDescriptionModel.Written());
            await PhotosReview.DescribeFolderAsync(window);
            await PhotosReview.WaitForFolderAsync(window, r => r is null, timeout);
        });
    }

    private sealed class ReviewPhotoDescriptionModel : IPhotoDescriptionModel
    {
        private readonly object _lock = new();
        private Func<int, PhotoDescriptionResult?> _script = _ => null;
        private TaskCompletionSource _changed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _asked;

        public static PhotoDescriptionResult Written() => PhotoDescriptionResult.Of(new PhotoDescription(
            "Deux personnes sous un arbre, en fin d'après-midi ; la lumière vient de la gauche.",
            "self-check", DateTimeOffset.Now));

        public void Hold() => Answer(_ => null);

        public void Answer(Func<int, PhotoDescriptionResult?> script)
        {
            TaskCompletionSource changed;
            lock (_lock)
            {
                _script = script;
                _asked = 0;
                changed = _changed;
                _changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            }
            changed.TrySetResult();
        }

        public async Task<PhotoDescriptionResult> DescribeAsync(byte[] jpeg, string prompt, CancellationToken cancellationToken)
        {
            while (true)
            {
                Task changed;
                lock (_lock)
                {
                    if (_script(_asked) is { } answer)
                    {
                        _asked++;
                        return answer;
                    }
                    changed = _changed.Task;
                }
                try
                {
                    await changed.WaitAsync(cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    return PhotoDescriptionResult.Failed(PhotoDescriptionFailure.Stopped);
                }
            }
        }
    }
}