using Deckle.Folders.Views;

namespace Deckle.Folders.App;

// The one content bar of the window (spec, Moving among folders 7): in each
// of Files, Media, Sizes and Map the window holds exactly one, shown, with its
// four drop-downs enabled, at the place and the height of the first one seen;
// the slot on its right holds the commands of Media and of Map and is empty
// in Files and in Sizes, which the window empties when the tool changes. The
// map's file types through the bar's Filter are in WalkFoldersMapAsync. Ends
// in Files, where the walk found it.
internal static partial class FoldersSelfCheck
{
    private static async Task WalkFoldersContentBarAsync(FoldersWindow window)
    {
        ContentBarReview? first = null;
        foreach ((string tool, bool commands) in new[] { ("files", false), ("photos", true), ("sizes", false), ("map", true) })
        {
            await window.ShowToolForReviewAsync(tool);
            ContentBarReview bar = window.ContentBarForReview();
            RequireBar(bar.Count == 1, $"The window held {bar.Count} content bars in the {tool} tool, not one.");
            RequireBar(bar.Visible, $"The content bar was not shown in the {tool} tool.");
            RequireBar(bar.ButtonsEnabled, $"The content bar's four buttons were not all shown and enabled in the {tool} tool.");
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
