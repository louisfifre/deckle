using static Deckle.Hosting.SelfCheck.SelfCheckCapture;
using Deckle.Contributions;
using Deckle.Diagnostics;
using Deckle.Hosting.SelfCheck;
using Deckle.Folders;
using Deckle.Folders.Views;
using Deckle.Core;
using Deckle.Vision;

namespace Deckle.Folders.App;

internal static partial class FoldersSelfCheck
{
    internal static async Task RunFoldersWalkAsync(FoldersWalkContext context)
    {
        var gate = new SelfCheckWalkGate(context.TargetView);
        try { await WalkFoldersAsync(context.Host, context.Report, context.Run, context.OutputFolder, context.Step, gate); }
        catch (OperationCanceledException) when (gate.Done) { }
        if (context.TargetView is not null && !gate.Reached) context.Report.Views = gate.Offered;
    }

    private static async Task WalkFoldersAsync(
        ContributionHost host, SelfCheckReport report, InterfaceCaptureRun run, string outputFolder, Action<string> step,
        SelfCheckWalkGate gate)
    {
        UseReviewPhotoDescriptions();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var window = (FoldersWindow)host.Ensure("folders");
        OffscreenWindow.ShowInactive(window);
        bool loaded = await WaitUntilLoadedAsync(window);
        if (loaded) window.SetPaneOpenForReview(false);

        Task Capture(string state, Func<Task>? reach = null) => CaptureState(state, reach, false);

        async Task CaptureState(string state, Func<Task>? reach, bool keepPopups)
        {
            gate.ThrowIfDone();
            bool photographed = gate.Photographs(state);
            step($"folders/{state}");
            var stateClock = System.Diagnostics.Stopwatch.StartNew();
            if (!loaded)
            {
                report.Surfaces.Add(new SelfCheckSurface("folders", state, null, false, clock.ElapsedMilliseconds, null, 0, 0, "window-capture"));
                return;
            }
            try
            {
                if (reach is not null) await reach();
                await Task.Delay(400);
            }
            catch (Exception ex)
            {
                report.Surfaces.Add(new SelfCheckSurface("folders", state, null, false, stateClock.ElapsedMilliseconds, null, 0, 0,
                    "window-capture", Error: $"{ExceptionTypeName.Of(ex)}: {ex.Message}"));
                report.Save(outputFolder);
                return;
            }
            if (!photographed) return;
            (int closed, int left) = keepPopups ? (0, 0) : await CloseTransientPopupsAsync(window);
            report.Surfaces.Add(await CaptureWindowFrameAsync(
                run, window, "folders", state, null, true, stateClock.ElapsedMilliseconds, closed, left));
            report.Save(outputFolder);
        }

        static void Check(bool holds, string what)
        {
            if (!holds) throw new InvalidOperationException(what);
        }

        string sample = SampleFolder.Create(Path.Combine(AppPaths.UserDataRoot, "self-check-sample"));
        if (!window.HasAddedFolders)
        {
            await Capture("empty");

            string file = Path.Combine(sample, "notes-2023.zip");
            string folder = Path.Combine(sample, "Documents");
            await Capture("empty-drop-file", async () =>
            {
                Check(await window.DropForReviewAsync(file), "A drop of a file alone did not show the folders-only message.");
                Check(!window.HasAddedFolders, "A drop of a file alone added a folder.");
            });
            Check(!await window.DropForReviewAsync(folder, file), "A drop of a folder and a file showed the folders-only message.");
            Check(window.HasAddedFolders, "A drop of a folder and a file added nothing.");
            await window.RemoveFolderForReviewAsync(folder);
            Check(!window.HasAddedFolders, "The folder added by the drop could not be removed.");
        }

        await Capture("files", () => window.AddFolderForReviewAsync(sample));
        await Capture("files-selected", () => window.SelectForReviewAsync("notes-2023.zip"));

        const string hovered = "Tarifs-2026.pdf";
        await Capture("files-row-actions", () => FilesReview.ShowRowActionsAsync(window, hovered));
        if (loaded) FilesReview.HideRowActions(window);

        await Capture("files-large-rows", () => FilesReview.ShowDisplayAsync(window, FileListDisplay.LargeRows));
        await Capture("files-large-rows-actions", () => FilesReview.ShowRowActionsAsync(window, hovered));
        if (loaded) FilesReview.HideRowActions(window);
        await Capture("files-gallery", () => FilesReview.ShowDisplayAsync(window, FileListDisplay.Gallery));
        await Capture("files-gallery-actions", () => FilesReview.ShowRowActionsAsync(window, hovered));
        if (loaded) FilesReview.HideRowActions(window);
        if (loaded) await WalkFoldersPreviewsAsync(window, Capture);
        if (loaded) await WalkFoldersReadingAsync(window, Capture);
        if (loaded) await FilesReview.ShowDisplayAsync(window, FileListDisplay.List);
        if (loaded) await WalkFoldersFileSelectionAsync(window, Capture);
        if (loaded) await WalkFoldersViewPropertiesAsync(window, Capture);
        if (loaded) await WalkFoldersPostersAsync(window, sample, Capture);

        foreach (string tool in window.ToolIds.Where(t => t != "files"))
            await Capture(tool, () => window.ShowToolForReviewAsync(tool));
        await WalkFoldersSizesAsync(window, sample, Capture);

        await window.ShowToolForReviewAsync("files");
        Check(window.PressedToolsForReview.SequenceEqual(["files"]), "In a folder with Files active, the pressed buttons were not Files alone.");
        Check(window.ClickToolButtonForReview("files"), "A click on the pressed Files button unpressed it.");
        Check(window.ActiveToolIdForReview == "files", "A click on the pressed Files button changed the tool.");
        await window.ShowToolForReviewAsync("sizes");
        Check(window.ClickToolButtonForReview("sizes") && window.ActiveToolIdForReview == "sizes", "A click on the pressed Sizes button did not keep it.");
        Check(window.PressedToolsForReview.SequenceEqual(["sizes"]), "After choosing Sizes, the pressed buttons were not Sizes alone.");
        await window.ShowToolForReviewAsync("files");

        await Capture("pane-open", async () =>
        {
            await window.ShowToolForReviewAsync("files");
            window.SetPaneOpenForReview(true);
        });
        Check(window.FolderTreeOverflowForReview() is { Count: 0 },
            $"In the opened pane the folder tree draws names past its edge instead of ending them with an ellipsis: {string.Join(", ", window.FolderTreeOverflowForReview())}.");
        window.SetPaneOpenForReview(false);

        await Capture("files-subfolder", () => window.OpenForReviewAsync("Photos"));
        if (loaded) await WalkFoldersPhotosAsync(report, run, outputFolder, step, window, sample, gate);

        await WalkFoldersMapAsync(window, sample, Capture);
        await WalkFoldersContentBarAsync(window);
        if (loaded) await WalkFoldersChromeAsync(window, sample);

        string deep = Path.Combine(sample, "Photos", "2026", "2026-06-14 Mariage");
        await Capture("address-rest", async () =>
        {
            await window.ShowToolForReviewAsync("files");
            await window.OpenPathForReviewAsync(deep);
            Check(window.AddressShowsFullPathForReview, "At rest, the address field folded a path that fits.");
        });
        await CaptureState("address-chevron", async () =>
        {
            Check(window.OpenAddressChevronForReview(1), "The chevron after the Photos folder did not open its list.");
            await Task.Delay(400);
            Check(window.OpenPresentersForReview > 0 && window.OpenMenusHaveFillForReview(),
                "The address bar's chevron list has no background of its own.");
        }, keepPopups: true);
        await Capture("address-text", () =>
        {
            window.EditAddressForReview();
            return Task.CompletedTask;
        });

        if (loaded) await WalkFoldersAddressCompletionAsync(window, sample, Capture);
        if (loaded) await WalkFoldersWidthsAsync(window, sample, Capture);
        if (loaded) await WalkFoldersFolderIconsAsync(report, run, outputFolder, step, window, sample, gate);
        if (loaded) await WalkFoldersSearchAsync(report, run, outputFolder, step, window, gate);
        if (loaded) await WalkFoldersAddedFoldersAsync(report, run, outputFolder, step, window, sample, gate);
        if (loaded) await WalkFoldersGroupsAsync(report, run, outputFolder, step, window, sample, gate);
    }
}
