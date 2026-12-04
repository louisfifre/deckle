using Deckle.Folders.Views;

namespace Deckle.Folders.App;

// The one content bar of the window (spec, Moving among folders 7): in each
// of Files, Media, Sizes and Map the window holds exactly one, shown, with its
// four drop-downs enabled, at the place and the height of the first one seen;
// the View is disabled in Sizes and Map, with its tooltip; the slot on its right holds the commands of Media, of Sizes (its
// progress, Stop and state) and of Map, and is empty in Files, which the window empties when the tool changes. The
// map's file types through the bar's Filter are in WalkFoldersMapAsync. Ends
// in Files, where the walk found it.
internal static partial class FoldersSelfCheck
{
    private static async Task WalkFoldersContentBarAsync(FoldersWindow window)
    {
        ContentBarReview? first = null;
        foreach ((string tool, bool commands) in new[] { ("files", false), ("photos", true), ("sizes", true), ("map", true) })
        {
            await window.ShowToolForReviewAsync(tool);
            ContentBarReview bar = window.ContentBarForReview();
            RequireBar(bar.Count == 1, $"The window held {bar.Count} content bars in the {tool} tool, not one.");
            RequireBar(bar.Visible, $"The content bar was not shown in the {tool} tool.");
            RequireBar(bar.ButtonsEnabled, $"The content bar's four buttons were not all shown and enabled in the {tool} tool.");
            // Sizes and Map show a list by their nature: the View button stays in
            // its place, disabled, with a tooltip that says so (spec, "Moving among
            // folders" 5 and 7); in Files and Media it is open.
            string? locked = tool switch { "sizes" => "Sizes shows a list", "map" => "Map shows a list", _ => null };
            RequireBar(bar.ViewEnabled == (locked is null), $"The bar's View was {(bar.ViewEnabled ? "enabled" : "disabled")} in the {tool} tool.");
            RequireBar(bar.ViewTip == locked, $"The bar's View said \"{bar.ViewTip}\" in the {tool} tool, not \"{locked}\".");
            RequireBar(bar.SlotHasCommands == commands,
                $"The bar's slot {(commands ? "was empty" : "still held commands")} in the {tool} tool.");
            if (first is null)
            {
                first = bar;
                continue;
            }
            RequireBar(Math.Abs(bar.X - first.X) < 0.5 && Math.Abs(bar.Y - first.Y) < 0.5 && Math.Abs(bar.RowHeight - first.RowHeight) < 0.5,
                $"The content bar stood at ({bar.X}, {bar.Y}), {bar.RowHeight} high in the {tool} tool, not at ({first.X}, {first.Y}), {first.RowHeight} high as in Files.");
        }
        await window.ShowToolForReviewAsync("files");
    }

    private static void RequireBar(bool holds, string what)
    {
        if (!holds) throw new InvalidOperationException(what);
    }
}
