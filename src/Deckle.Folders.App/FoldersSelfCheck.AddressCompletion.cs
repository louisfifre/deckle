using Deckle.Core;
using Deckle.Folders.Views;

namespace Deckle.Folders.App;

internal static partial class FoldersSelfCheck
{
    private static async Task WalkFoldersAddressCompletionAsync(
        FoldersWindow window, string sample, Func<string, Func<Task>?, Task> capture)
    {
        await window.OpenPathForReviewAsync(sample);
        string expected = Path.Combine(sample, "Documents");
        await capture("address-completion", async () =>
        {
            IReadOnlyList<string> suggestions = await window.TypeAddressForReviewAsync(Path.Combine(sample, "Doc"));
            RequireBar(suggestions.Contains(expected, FolderPaths.Comparer),
                $"Typing \"Doc\" in the address field lists [{string.Join(" | ", suggestions)}], not {expected}.");
            RequireBar(suggestions.All(s => Path.GetFileName(s).StartsWith("Doc", StringComparison.OrdinalIgnoreCase)),
                $"Typing \"Doc\" lists a folder whose name does not start with it: [{string.Join(" | ", suggestions)}].");

            await window.ChooseAddressSuggestionForReviewAsync(expected);
            await Task.Delay(600);
            RequireBar(window.CurrentFolderNameForReview == "Documents",
                $"Choosing the suggestion opened {window.CurrentFolderNameForReview ?? "nothing"}, not Documents.");
        });
        await window.OpenPathForReviewAsync(sample);
    }
}
