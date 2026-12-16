using Deckle.Folders;
using Deckle.Folders.Views;

namespace Deckle.Folders.App;

internal static partial class FoldersSelfCheck
{
    private static async Task WalkFoldersPreviewsAsync(
        FoldersWindow window, Func<string, Func<Task>?, Task> capture)
    {
        await capture("files-gallery-previews", async () =>
        {
            await FilesReview.ShowDisplayAsync(window, FileListDisplay.Gallery);
            await FilesReview.RequirePreviewsAsync(window, SampleFolder.PdfFileName, SampleFolder.MarkdownFileName);
        });

        await capture("files-gallery-code-preview", async () =>
        {
            await window.OpenForReviewAsync("Documents");
            await FilesReview.ShowDisplayAsync(window, FileListDisplay.Gallery);
            await FilesReview.RequirePreviewsAsync(window, SampleFolder.CodeFileName);
            FilesReview.RequireCodePreview(window, SampleFolder.CodeFileName, "namespace Exemple;");
        });
        window.GoBackForReview();
        await Task.Delay(500);
    }
}
