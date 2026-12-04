using Deckle.Folders;
using Deckle.Folders.Views;

namespace Deckle.Folders.App;

// The self-check's walk of the pictures of folders and photos and of the
// gallery's Hide extensions (spec, "Looking at files" 4 and 5), called from
// WalkFoldersAsync after the properties' walk, in the sample's root. A folder
// "Film exemple" holding a folder.jpg (the poster, glossary of the movies) is
// made inside Documents\Notes: its tile in the gallery and its row in the
// large rows must show a picture, and inside it the folder.jpg file itself, a
// photo, must show its own. Hide extensions is set from the bar's View menu
// toggle (offered only in the gallery) and a tile's name is read as drawn,
// with and without its extension; the file that keeps the choice is read
// again. The folder made is removed and the choice put back off, the display
// back to the list, as the walk found them.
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

            // Inside, the photo itself is the picture of its row.
            await window.OpenPathForReviewAsync(film);
            await capture("files-large-rows-photo", async () =>
            {
                await FilesReview.ShowDisplayAsync(window, FileListDisplay.LargeRows);
                await FilesReview.RequireLargePicturesAsync(window, FolderPoster.FileName);
            });

            // Hide extensions: offered in the gallery only, off to begin with.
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
