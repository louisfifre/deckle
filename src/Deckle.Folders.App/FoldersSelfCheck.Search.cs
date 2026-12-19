using static Deckle.Hosting.SelfCheck.SelfCheckCapture;
using Deckle.Diagnostics;
using Deckle.Hosting.SelfCheck;
using Deckle.Folders;
using Deckle.Folders.Views;
using Deckle.Vision;

namespace Deckle.Folders.App;

internal static partial class FoldersSelfCheck
{
    private sealed class FixedCommandPaletteProbe(bool installed) : ICommandPaletteProbe
    {
        public bool IsInstalled() => installed;
    }

    private static async Task WalkFoldersSearchAsync(
        SelfCheckReport report, InterfaceCaptureRun run, string outputFolder, Action<string> step,
        FoldersWindow window, SelfCheckWalkGate gate)
    {
        gate.ThrowIfDone();

        async Task Capture(string state, Func<Task> reach)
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
            if (photographed)
            {
                report.Surfaces.Add(await CaptureWindowFrameAsync(
                    run, window, "folders", state, null, true, clock.ElapsedMilliseconds, 0, 0));
                report.Save(outputFolder);
            }
            window.CloseSearchForReview();
            await Task.Delay(300);
        }

        async Task Open(bool installed)
        {
            if (!window.IsSearchEnabledForReview)
                throw new InvalidOperationException("The search button is disabled with a folder added.");
            if (!await window.OpenSearchForReviewAsync(new FixedCommandPaletteProbe(installed)))
                throw new InvalidOperationException("The search panel did not open.");
        }

        await Capture("search-palette-absent", () => Open(installed: false));
        await Capture("search-palette-present", () => Open(installed: true));
    }
}
