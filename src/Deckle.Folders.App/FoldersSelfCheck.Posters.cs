using Deckle.Folders;
using Deckle.Folders.Views;

namespace Deckle.Folders.App;

internal static partial class FoldersSelfCheck
{
    private const string PosterFolderName = "Film exemple";

    private static async Task WalkFoldersPostersAsync(
        FoldersWindow window, string sample, Func<string, Func<Task>?, Task> capture)
    {
        string notes = Path.Combine(sample, "Documents", "Notes");
        string film = Path.Combine(notes, PosterFolderName);
        Directory.CreateDirectory(film);
        File.WriteAllBytes(Path.Combine(film, FolderPoster.FileName), SamplePhotos.PosterJpeg());
        try
        {
            await FilesReview.ShowDisplayAsync(window, FileListDisplay.List);
            await window.OpenPathForReviewAsync(notes);
            await capture("files-large-rows-poster", async () =>
            {
                await FilesReview.ShowDisplayAsync(window, FileListDisplay.LargeRows);
                await FilesReview.RequireLargePicturesAsync(window, PosterFolderName);
            });
            await capture("files-gallery-poster", async () =>
            {
                await FilesReview.ShowDisplayAsync(window, FileListDisplay.Gallery);
                await FilesReview.RequirePreviewsAsync(window, PosterFolderName);
            });

            await window.OpenPathForReviewAsync(film);
            await capture("files-large-rows-photo", async () =>
            {
                await FilesReview.ShowDisplayAsync(window, FileListDisplay.LargeRows);
                await FilesReview.RequireLargePicturesAsync(window, FolderPoster.FileName);
            });

            FilesReview.RequireNoHideExtensionsToggle(window);
            await window.OpenPathForReviewAsync(notes);
            await FilesReview.ShowDisplayAsync(window, FileListDisplay.Gallery);
            await capture("files-gallery-hide-extensions", async () =>
            {
                await FilesReview.ChooseHideExtensionsAsync(window, false, "Recette-pain.md", PosterFolderName);
                await FilesReview.ChooseHideExtensionsAsync(window, true, "Recette-pain.md", PosterFolderName);
            });
            FilesReview.RequireHideExtensionsSaved();
        }
        finally
        {
            window.ChooseHideExtensionsForReview(false);
            await FilesReview.ShowDisplayAsync(window, FileListDisplay.List);
            await window.OpenPathForReviewAsync(sample);
            try { Directory.Delete(film, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }
}
