using Deckle.Folders;
using Deckle.Folders.Views;
using Deckle.FolderMap;

namespace Deckle.Folders.App;

// The map's states in the self-check's walk of Deckle Folders: the list on a
// sample project (12.8b), an item selected with its panel and graph (12.8a),
// the "always read" box ticked with its total (12.8c), a filter that leaves no
// row, the list by sections with an item that has no link (12.8a), the large
// graph with an item chosen and the list it gives back (12.9), and a folder
// with nothing of the kind (12.14). The project is written under the sample folder
// (MapSampleFolder) once the file tool's states are photographed, so those
// images stay as they were, and before the address bar's text mode, which
// stays open across navigation and would hide the path in these images.
internal static partial class FoldersSelfCheck
{
    private static async Task WalkFoldersMapAsync(FoldersWindow window, string sample, Func<string, Func<Task>?, Task> capture)
    {
        MapSampleFolder.Create(sample);

        // Adding the known sample folder opens it again at its root.
        await capture("map-list", async () =>
        {
            await window.AddFolderForReviewAsync(sample);
            await window.OpenForReviewAsync(MapSampleFolder.RelativePath);
            await window.ShowToolForReviewAsync("map");
        });
        await capture("map-selected", () => window.SelectForReviewAsync(@".claude\skills\publier-version\SKILL.md"));

        // Enter on the selected row opens its file, through a launcher that
        // only records it: nothing leaves the app.
        var launcher = new RecordingLauncher();
        if (!MapReview.OpenSelected(window, launcher)) throw new InvalidOperationException("No map row was selected to open.");
        for (int waited = 0; launcher.Opened is null && waited < 2000; waited += 50) await Task.Delay(50);
        if (launcher.Opened?.EndsWith(@"publier-version\SKILL.md", StringComparison.OrdinalIgnoreCase) != true)
            throw new InvalidOperationException($"Opening the selected map row asked for {launcher.Opened ?? "nothing"}, not the skill's file.");

        // One click on the selected row opens it too, Windows' click mode
        // forced to single for this click only.
        var clicked = new RecordingLauncher();
        if (!MapReview.SingleClickSelected(window, clicked)) throw new InvalidOperationException("The selected map row was not on screen to click.");
        for (int waited = 0; clicked.Opened is null && waited < 2000; waited += 50) await Task.Delay(50);
        if (clicked.Opened?.EndsWith(@"publier-version\SKILL.md", StringComparison.OrdinalIgnoreCase) != true)
            throw new InvalidOperationException($"One click on the selected map row asked for {clicked.Opened ?? "nothing"}, not the skill's file.");

        // The filter by file type: the code files leave the list.
        await capture("map-family-filter", () =>
        {
            MapReview.SetFamilyShown(window, MapFileFamily.Code, false);
            return Task.CompletedTask;
        });
        MapReview.SetFamilyShown(window, MapFileFamily.Code, true);

        await capture("map-always-read", () =>
        {
            MapReview.SetAlwaysReadOnly(window, true);
            return window.SelectForReviewAsync("CLAUDE.md");
        });
        // A filter that leaves no row: "always read" keeps only context
        // files, and their box is unticked (spec, Open 33).
        await capture("map-no-match", () =>
        {
            MapReview.SetKindShown(window, MapItemKind.ContextFile, false);
            return Task.CompletedTask;
        });
        MapReview.SetKindShown(window, MapItemKind.ContextFile, true);
        MapReview.SetAlwaysReadOnly(window, false);

        // By sections (12.8a), with an item that has no link selected, whose
        // panel says so where the graph would be (spec, Open 33).
        await capture("map-sections", () =>
        {
            MapReview.SetBySections(window, true);
            return window.SelectForReviewAsync("LICENSE");
        });
        // The same filters by sections: "always read" leaves only the context
        // files' section, the others emptied and gone, and the total row.
        await capture("map-sections-always-read", () =>
        {
            MapReview.SetAlwaysReadOnly(window, true);
            return window.SelectForReviewAsync("CLAUDE.md");
        });
        MapReview.SetAlwaysReadOnly(window, false);
        MapReview.SetBySections(window, false);

        // The large graph (12.9) with the skill chosen, it and its neighbours
        // standing out, then the list it gives back, on the same row.
        await capture("map-large-graph", async () =>
        {
            await window.SelectForReviewAsync(@".claude\skills\publier-version\SKILL.md");
            MapReview.SetLargeGraph(window, true);
        });
        await capture("map-large-graph-left", () =>
        {
            MapReview.SetLargeGraph(window, false);
            return Task.CompletedTask;
        });

        await capture("map-nothing", async () =>
        {
            await window.AddFolderForReviewAsync(sample);
            await window.OpenForReviewAsync("Documents");
            await window.ShowToolForReviewAsync("map");
        });

        // The walk goes on in the file tool, where the map found it.
        await window.ShowToolForReviewAsync("files");
    }

    private sealed class RecordingLauncher : IFileLauncher
    {
        public volatile string? Opened;

        public LaunchOutcome Open(string path)
        {
            Opened = path;
            return new LaunchOutcome(LaunchStatus.Launched);
        }

        public LaunchOutcome ShowInFolder(string path) => new(LaunchStatus.Launched);
    }
}
