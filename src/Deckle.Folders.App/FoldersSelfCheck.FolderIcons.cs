using static Deckle.Hosting.SelfCheck.SelfCheckCapture;
using Deckle.Diagnostics;
using Deckle.Hosting.SelfCheck;
using Deckle.Folders.Views;
using Deckle.Core;
using Deckle.Vision;

namespace Deckle.Folders.App;

internal static partial class FoldersSelfCheck
{
    private static readonly (string[] Path, IconChoice Icon)[] SampleFolderIcons =
    [
        ([], new IconChoice(IconSymbol.Folder, IconTint.Accent, false)),
        (["Photos"], new IconChoice(IconSymbol.Photos, IconTint.Orange, true)),
        (["Documents"], new IconChoice(IconSymbol.Documents, IconTint.Green, false)),
        (["Documents", "Notes"], new IconChoice(IconSymbol.Favorite, IconTint.Red, false)),
        (["Projets"], new IconChoice(IconSymbol.Code, IconTint.Purple, true)),
    ];

    private static async Task WalkFoldersFolderIconsAsync(
        SelfCheckReport report, InterfaceCaptureRun run, string outputFolder, Action<string> step,
        FoldersWindow window, string sample, SelfCheckWalkGate gate)
    {
        gate.ThrowIfDone();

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

        async Task OpenPicker()
        {
            if (!window.OpenIconPickerForReview())
                throw new InvalidOperationException("The icon picker did not open.");
            await Task.Delay(300);
        }

        await Capture("folder-icon-picker", async () =>
        {
            await window.AddFolderForReviewAsync(sample);
            window.ChangeFolderIconForReview(sample, SampleFolderIcons[0].Icon);
            await OpenPicker();
        }, keepPopups: true);
        window.CloseIconPickerForReview();
        await Task.Delay(300);

        await Capture("folder-icons-pane", async () =>
        {
            foreach ((string[] parts, IconChoice icon) in SampleFolderIcons)
            {
                string path = Path.Combine([sample, .. parts]);
                await window.AddFolderForReviewAsync(path);
                window.ChangeFolderIconForReview(path, icon);
            }
            await window.AddFolderForReviewAsync(sample);
        });

        await Capture("folder-icons-pane-open", async () =>
        {
            await window.AddFolderForReviewAsync(sample);
            await Task.Delay(60);
            CollectGarbageNow();
            window.SetPaneOpenForReview(true);
        });

        await Capture("folders-home", () =>
        {
            window.NavigateHomeForReview();
            if (!window.AtHomeForReview) throw new InvalidOperationException("The window does not stand at Home.");
            return Task.CompletedTask;
        });
        await Capture("folders-home-back", async () =>
        {
            if (!window.OpenHomeTileForReview(Path.Combine(sample, "Photos")))
                throw new InvalidOperationException("The Home page has no tile for the Photos folder.");
            await Task.Delay(300);
            if (window.AtHomeForReview) throw new InvalidOperationException("A tile did not open its folder.");
            window.GoBackForReview();
            if (!window.AtHomeForReview) throw new InvalidOperationException("Back did not return to Home.");
            if (!window.CanGoForwardForReview) throw new InvalidOperationException("Forward is not enabled after Back to Home.");
        });
        window.SetPaneOpenForReview(false);

        await Capture("folder-icon-picker-background", async () =>
        {
            await window.AddFolderForReviewAsync(Path.Combine(sample, "Photos"));
            await OpenPicker();
        }, keepPopups: true);
        window.CloseIconPickerForReview();
        await Task.Delay(300);

        await Capture("tool-per-folder", async () =>
        {
            string other = Path.Combine(sample, "Photos");
            await window.AddFolderForReviewAsync(sample);
            await window.ShowToolForReviewAsync("photos");
            await window.AddFolderForReviewAsync(other);
            if (window.ActiveToolIdForReview != "files")
                throw new InvalidOperationException(
                    $"The second added folder opened in {window.ActiveToolIdForReview}, not in Files: the first one's tool carried over.");
            await window.AddFolderForReviewAsync(sample);
            if (window.ActiveToolIdForReview != "photos")
                throw new InvalidOperationException(
                    $"The first added folder opened in {window.ActiveToolIdForReview} on coming back, not in Photos: it did not keep its tool.");
        });
        await window.ShowToolForReviewAsync("files");
        await window.AddFolderForReviewAsync(Path.Combine(sample, "Photos"));
        await window.ShowToolForReviewAsync("files");
    }

    private static void CollectGarbageNow()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }
}
