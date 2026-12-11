using Deckle.Folders;
using Deckle.Folders.Views;
using Deckle.FolderMap;

namespace Deckle.Folders.App;

internal static partial class FoldersSelfCheck
{
    private static async Task WalkFoldersMapAsync(FoldersWindow window, string sample, Func<string, Func<Task>?, Task> capture)
    {
        MapSampleFolder.Create(sample);

        await capture("map-list", async () =>
        {
            await window.AddFolderForReviewAsync(sample);
            await window.OpenForReviewAsync(MapSampleFolder.RelativePath);
            await window.ShowToolForReviewAsync("map");
        });
        await capture("map-selected", () => window.SelectForReviewAsync(@".claude\skills\publier-version\SKILL.md"));

        if (MapReview.DetailsOrderMismatch(window) is { } disorder)
            throw new InvalidOperationException(disorder);
        await WalkFoldersDetailsMapItemAsync(window);

        var launcher = new RecordingLauncher();
        if (!MapReview.OpenSelected(window, launcher)) throw new InvalidOperationException("No map row was selected to open.");
        for (int waited = 0; launcher.Opened is null && waited < 2000; waited += 50) await Task.Delay(50);
        if (launcher.Opened?.EndsWith(@"publier-version\SKILL.md", StringComparison.OrdinalIgnoreCase) != true)
            throw new InvalidOperationException($"Opening the selected map row asked for {launcher.Opened ?? "nothing"}, not the skill's file.");

        var clicked = new RecordingLauncher();
        if (!MapReview.SingleClickSelected(window, clicked)) throw new InvalidOperationException("The selected map row was not on screen to click.");
        for (int waited = 0; clicked.Opened is null && waited < 2000; waited += 50) await Task.Delay(50);
        if (clicked.Opened?.EndsWith(@"publier-version\SKILL.md", StringComparison.OrdinalIgnoreCase) != true)
            throw new InvalidOperationException($"One click on the selected map row asked for {clicked.Opened ?? "nothing"}, not the skill's file.");

        IReadOnlyList<string> graphKeys = MapReview.GraphMenuKeys(window)
            ?? throw new InvalidOperationException("The map's graph held no node of the selected item to right-click.");
        IReadOnlyList<string> fileKeys = MapReview.MenuKeys(window, "LICENSE")
            ?? throw new InvalidOperationException("The map's list held no LICENSE row.");
        RequireBar(graphKeys.SequenceEqual(fileKeys),
            $"The graph's node menu holds [{string.Join(", ", graphKeys)}], not the list's [{string.Join(", ", fileKeys)}].");
        await window.SelectForReviewAsync(@".claude\skills\publier-version\SKILL.md");
        for (int waited = 0; MapReview.GraphLineTips(window) is not { Count: > 0 } && waited < 3000; waited += 100) await Task.Delay(100);

        var overMiddle = MapReview.GraphHover(window)
            ?? throw new InvalidOperationException("The map's graph held no middle node to hover.");
        RequireBar(overMiddle.Over.All(n => n.Opacity == 1), "The pointer over the graph's middle node dimmed one of its nodes.");
        if (overMiddle.Over.Count > 2)
        {
            string neighbour = overMiddle.Over[1].Name;
            var overNeighbour = MapReview.GraphHover(window, neighbour)
                ?? throw new InvalidOperationException($"The map's graph held no node {neighbour} to hover.");
            RequireBar(overNeighbour.Over[0].Opacity == 1 && overNeighbour.Over.First(n => n.Name == neighbour).Opacity == 1,
                "The pointer over a neighbour in the graph dimmed that neighbour or the middle node.");
            RequireBar(overNeighbour.Over.Skip(1).Where(n => n.Name != neighbour).All(n => n.Opacity < 1),
                "The pointer over a neighbour in the graph did not dim the other neighbours.");
            RequireBar(overNeighbour.Away.All(n => n.Opacity == 1), "The pointer leaving a node of the graph left a node dimmed.");
        }

        IReadOnlyList<string> ways = MapReview.LinkWays;
        IReadOnlyList<(string Name, string? ToolTip)> tips = MapReview.GraphLineTips(window)
            ?? throw new InvalidOperationException("The map's graph held no line to hover for its type.");
        RequireBar(tips.Count > 0, "The map's graph drew no link line.");
        RequireBar(tips.All(t => t.ToolTip is { Length: > 0 } tip && ways.Any(w => tip.StartsWith(w, StringComparison.Ordinal))),
            $"A link line of the graph has no type for its tooltip: [{string.Join(" | ", tips.Select(t => t.Name + ": " + t.ToolTip))}].");
        RequireBar(tips.Any(t => t.ToolTip!.Contains(" · ", StringComparison.Ordinal)),
            "No link line of the graph names the kind of its link (link, import or mention).");
        IReadOnlyList<string> listed = MapReview.LinkListLines(window);
        RequireBar(listed.Count > 0 && listed.All(l => ways.Any(w => l.Contains(" · " + w, StringComparison.Ordinal))),
            $"A link of the list does not say its type beside its name: [{string.Join(" | ", listed)}].");

        int allRows = MapReview.RowCount(window);
        RequireBar(window.FilterFamiliesForReview.Contains(MapFileFamily.Code),
            "The bar's Filter did not offer Code in the map of the sample project.");
        await capture("map-family-filter", () =>
        {
            MapReview.SetFamilyShown(window, MapFileFamily.Code, false);
            RequireBar(MapReview.RowCount(window) < allRows, "Unticking Code in the bar's Filter left the map's rows as they were.");
            return Task.CompletedTask;
        });
        MapReview.SetFamilyShown(window, MapFileFamily.Code, true);
        RequireBar(MapReview.RowCount(window) == allRows, "Ticking Code again in the bar's Filter did not bring the map's rows back.");

        window.ChooseSortAndGroupForReview(FileSortKey.Size, true, FileGrouping.None);
        IReadOnlyList<long?> sizes = MapReview.RowSizes(window);
        RequireBar(MapReview.RowCount(window) == allRows, "Sorting in the bar changed the number of the map's rows.");
        RequireBar(sizes.Count > 1 && sizes[0] is not null && sizes[0] == sizes.Max(),
            $"Sorting the map by size, largest first, left a first row of {sizes.FirstOrDefault()?.ToString() ?? "no size"} bytes, not the largest ({sizes.Max()}).");
        RequireBar(sizes.Zip(sizes.Skip(1)).All(pair => (pair.First ?? -1) >= (pair.Second ?? -1)),
            "Sorting the map by size, largest first, left a row larger than the one above it.");
        window.ChooseSortAndGroupForReview(FileSortKey.Size, false, FileGrouping.None);
        sizes = MapReview.RowSizes(window);
        RequireBar(sizes.Zip(sizes.Skip(1)).All(pair => (pair.First ?? -1) <= (pair.Second ?? -1)),
            "Sorting the map by size, smallest first, left a row smaller than the one above it.");
        window.ChooseSortAndGroupForReview(FileSortKey.Name, false, FileGrouping.Type);
        RequireBar(MapReview.RowCount(window) == allRows, "Grouping by type in the bar changed the number of the map's rows.");
        RequireBar(window.ContentBarForReview().ButtonsEnabled, "The bar's buttons were not all enabled in the map.");
        window.ChooseSortAndGroupForReview(FileSortKey.Name, false, FileGrouping.None);

        await WalkFoldersMapSelectionAsync(window, allRows);

        await WalkFoldersMapStopAsync(window, allRows);

        await capture("map-always-read", async () =>
        {
            MapReview.SetAlwaysReadOnly(window, true);
            await window.SelectForReviewAsync("CLAUDE.md");
            await Task.Delay(300);
            (string Text, string? ToolTip)? read = MapReview.DetailsValue(window, MapReview.ReadLabel);
            RequireBar(read is { Text: "Always", ToolTip: "At the start of every session" },
                $"The map's panel reads \"{read?.Text}\" (tooltip \"{read?.ToolTip}\") for CLAUDE.md, not \"Always\" with the sentence on hover.");
        });
        await capture("map-no-match", () =>
        {
            MapReview.SetKindShown(window, MapItemKind.ContextFile, false);
            return Task.CompletedTask;
        });
        MapReview.SetKindShown(window, MapItemKind.ContextFile, true);
        MapReview.SetAlwaysReadOnly(window, false);

        await capture("map-sections", () =>
        {
            MapReview.SetBySections(window, true);
            return window.SelectForReviewAsync("LICENSE");
        });
        await capture("map-sections-always-read", () =>
        {
            MapReview.SetAlwaysReadOnly(window, true);
            return window.SelectForReviewAsync("CLAUDE.md");
        });
        MapReview.SetAlwaysReadOnly(window, false);
        MapReview.SetBySections(window, false);

        string licence = Path.Combine(sample, MapSampleFolder.RelativePath, "LICENSE");
        MapReview.SetMark(window, licence, FileMark.Delete);
        await WalkFoldersApplySummaryAsync(window, "Map", 1, new FileInfo(licence).Length);
        RequireBar(File.Exists(licence), "Cancelling the map's summary removed the marked file.");
        MapReview.SetMark(window, licence, FileMark.None);
        (bool mapOffered, _) = window.ApplyButtonForReview();
        RequireBar(!mapOffered, "\"Apply marks…\" stayed in the bar with no file marked Delete in the map.");

        await WalkFoldersMapItemMenuAsync(window, capture);

        await capture("map-nothing", async () =>
        {
            await window.AddFolderForReviewAsync(sample);
            await window.OpenForReviewAsync("Documents");
            await window.ShowToolForReviewAsync("map");
        });

        await window.ShowToolForReviewAsync("files");
    }

    private static async Task WalkFoldersMapSelectionAsync(FoldersWindow window, int allRows)
    {
        IReadOnlyList<string> two = MapReview.SelectRows(window, "CLAUDE.md", "README.md");
        await Task.Delay(300);
        RequireBar(two.Count == 2 && MapReview.SelectedNames(window).Count == 2,
            $"Selecting two rows of the map left [{string.Join(", ", MapReview.SelectedNames(window))}] selected, not two.");
        RequireBar(MapReview.TapEmpty(window) && MapReview.SelectedNames(window).Count == 0,
            "A click on the empty part of the map's list left its selection as it was.");

        foreach ((string name, string[] tags) in new[] { ("CLAUDE.md", new[] { "mapped" }), ("README.md", new[] { "mapped", "other" }) })
        {
            await window.SelectForReviewAsync(name);
            await window.SetPropertiesEditForReviewAsync(true);
            foreach (string tag in tags) await window.AddLabelForReviewAsync("Tags", tag);
            await window.SetPropertiesEditForReviewAsync(false);
        }
        IReadOnlyList<(string Title, int Count)> sections = await MapReview.GroupByPropertyAsync(window, "Tags");
        RequireBar(sections.Select(s => s.Title).SequenceEqual(["mapped", "other", "No tags"]),
            $"Grouped by Tags, the map's list showed the sections [{string.Join(" | ", sections.Select(s => $"{s.Title} {s.Count}"))}], not mapped, other, No tags.");
        RequireBar(sections[0].Count == 2 && sections[1].Count == 1 && sections[2].Count == allRows - 2,
            $"Grouped by Tags, the map's sections held {string.Join(", ", sections.Select(s => s.Count))} rows, not 2, 1 and {allRows - 2}.");

        window.ChooseGroupForReview(FileGrouping.None);
        await Task.Delay(300);
        foreach (string name in new[] { "CLAUDE.md", "README.md" })
        {
            await window.SelectForReviewAsync(name);
            await window.SetPropertiesEditForReviewAsync(true);
            foreach (string tag in new[] { "mapped", "other" }) await window.RemoveLabelChipForReviewAsync(tag);
            await window.SetPropertiesEditForReviewAsync(false);
        }
        MapReview.TapEmpty(window);
    }

    private static async Task WalkFoldersMapStopAsync(FoldersWindow window, int allRows)
    {
        MapReview.HoldReading(window);
        Task? reading = null;
        try
        {
            reading = window.RefreshForReviewAsync();
            for (int waited = 0; !MapReview.ReadingShown(window) && waited < 5000; waited += 50) await Task.Delay(50);
            RequireBar(MapReview.ReadingShown(window), "The map showed no reading line with its Stop button while it read.");
            RequireBar(MapReview.ReadingText(window).Length > 0, "The map's reading line said nothing of how far it was.");
            MapReview.StopReading(window);
            await reading.WaitAsync(SizesPatience);
        }
        finally
        {
            MapReview.ReleaseReading(window);
            if (reading is not null) await reading.WaitAsync(SizesPatience);
        }
        RequireBar(MapReview.StoppedMessage(window) is { Length: > 0 }, "Stop on the map's reading did not say that the reading was stopped.");
        RequireBar(!MapReview.ReadingShown(window), "The map's reading line stayed after Stop.");

        await window.RefreshForReviewAsync();
        RequireBar(MapReview.StoppedMessage(window) is null, "A new reading of the map kept the message of the one stopped.");
        RequireBar(MapReview.RowCount(window) == allRows, "A new reading after Stop did not give the map's rows back.");

        MapReview.HoldReading(window);
        Task? other = null;
        try
        {
            other = window.OpenForReviewAsync(".claude");
            for (int waited = 0; !MapReview.ReadingShapesShown(window) && waited < 5000; waited += 50) await Task.Delay(50);
            RequireBar(MapReview.ReadingShapesShown(window), "The map showed no grey shapes in its list's layout while another folder was read.");
            RequireBar(MapReview.ReadingShown(window), "The map's reading line was gone while the grey shapes stood.");
            MapReview.StopReading(window);
            await other.WaitAsync(SizesPatience);
        }
        finally
        {
            MapReview.ReleaseReading(window);
            if (other is not null) await other.WaitAsync(SizesPatience);
        }
        RequireBar(!MapReview.ReadingShapesShown(window), "The map's grey shapes stayed after its reading ended.");
        await window.OpenForReviewAsync("..");
        RequireBar(MapReview.RowCount(window) == allRows, "Coming back to the map's folder did not give its rows back.");
    }

    private static async Task WalkFoldersMapItemMenuAsync(FoldersWindow window, Func<string, Func<Task>?, Task> capture)
    {
        const string file = "LICENSE";
        IReadOnlyList<string> keys = MapReview.MenuKeys(window, file)
            ?? throw new InvalidOperationException($"The map's list held no {file} row.");
        await window.ShowToolForReviewAsync("files");
        IReadOnlyList<string> filesKeys = FilesReview.MenuKeys(window, file);
        await window.ShowToolForReviewAsync("map");
        RequireBar(keys.SequenceEqual(filesKeys),
            $"The map's menu of {file} holds [{string.Join(", ", keys)}], not the file tool's [{string.Join(", ", filesKeys)}].");
        RequireBar(!keys.Contains("Marks_Clear"), $"The map's menu of unmarked {file} offered Clear mark.");

        IReadOnlyList<string>? buttonKeys = null;
        await capture("map-item-menu", () =>
        {
            buttonKeys = MapReview.ShowRowMenu(window, file);
            return Task.CompletedTask;
        });
        MapReview.HideMenu(window);
        RequireBar(buttonKeys is not null && buttonKeys.SequenceEqual(keys),
            $"The map's button of three dots showed [{string.Join(", ", buttonKeys ?? [])}], not the right click's [{string.Join(", ", keys)}].");

        RequireBar(MapReview.InvokeMenu(window, file, "Marks_Delete"), "The map's menu had no Delete entry to run.");
        RequireBar(MapReview.CheckMarkWord(window, file, FileMark.Delete) is null,
            MapReview.CheckMarkWord(window, file, FileMark.Delete) ?? "");
        (bool offered, _) = window.ApplyButtonForReview();
        RequireBar(offered, "\"Apply marks…\" was not offered at once after Delete in the map's menu.");

        RequireBar(MapReview.InvokeMenu(window, file, "Marks_Keep"), "The map's menu had no Keep entry to run.");
        RequireBar(MapReview.CheckMarkWord(window, file, FileMark.Keep) is null,
            MapReview.CheckMarkWord(window, file, FileMark.Keep) ?? "");
        (offered, _) = window.ApplyButtonForReview();
        RequireBar(!offered, "\"Apply marks…\" stayed in the bar after Keep in the map's menu.");
        RequireBar(MapReview.MenuKeys(window, file)?.Contains("Marks_Clear") == true, $"The map's menu of marked {file} offered no Clear mark.");

        await window.ShowToolForReviewAsync("files");
        await FilesReview.RequireMarkWordAsync(window, file, FileMark.Keep);
        await window.ShowToolForReviewAsync("map");

        RequireBar(MapReview.InvokeMenu(window, file, "Marks_Clear"), "The map's menu had no Clear mark entry to run.");
        RequireBar(MapReview.CheckMarkWord(window, file, FileMark.None) is null,
            MapReview.CheckMarkWord(window, file, FileMark.None) ?? "");
    }

    private sealed class RecordingLauncher : IFileLauncher
    {
        public volatile string? Opened;

        public LaunchOutcome Open(string path)
        {
            Opened = path;
            return new LaunchOutcome(LaunchStatus.Launched);
        }

        public volatile string? Shown;

        public LaunchOutcome ShowInFolder(string path)
        {
            Shown = path;
            return new LaunchOutcome(LaunchStatus.Launched);
        }
    }
}
