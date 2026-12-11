using Deckle.Folders;
using Deckle.Folders.Views;

namespace Deckle.Folders.App;

internal static partial class FoldersSelfCheck
{
    private static async Task WalkFoldersDetailsPhotoInMediaAsync(FoldersWindow window)
    {
        static void Require(bool holds, string what)
        {
            if (!holds) throw new InvalidOperationException(what);
        }

        await window.SelectForReviewAsync("DSC_0207.JPG");
        Require(await window.PropertiesEditorPresentForReviewAsync(), "The pane of a photo selected in Media holds no Edit button.");
        await window.SetPropertiesEditForReviewAsync(true);
        await window.AddLabelForReviewAsync("Tags", "sample");
        await window.SetPropertiesEditForReviewAsync(false);
        Require((await window.PropertiesTextsForReviewAsync()).Contains("sample"),
            "The tag \"sample\" given to a photo in Media did not show after leaving Edit.");

        IReadOnlyList<string> sections = await window.DetailsSectionTitlesForReviewAsync();
        int properties = IndexOfTitle(sections, "Properties");
        int camera = IndexOfTitle(sections, "Capture");
        Require(properties >= 0 && camera >= 0 && properties < camera,
            $"The photo's pane shows its sections as [{string.Join(", ", sections)}], not the properties group before the camera's.");

        Require(await window.DetailsReadFromFileShownForReviewAsync() == false,
            "The camera's group showed its caption \"Read from the file\" outside Edit, or the pane holds none.");
        await window.SetPropertiesEditForReviewAsync(true);
        Require((await window.DetailsSectionTitlesForReviewAsync()).Contains("Capture"),
            "The camera's group left the photo's pane in Edit.");
        Require(await window.DetailsReadFromFileShownForReviewAsync() == true,
            "In Edit, the camera's group did not say \"Read from the file\".");
        Require(await window.RemoveLabelChipForReviewAsync("sample"), "The chip \"sample\" of the photo could not be taken off.");
        await window.SetPropertiesEditForReviewAsync(false);
    }

    private static int IndexOfTitle(IReadOnlyList<string> titles, string title)
    {
        for (int i = 0; i < titles.Count; i++)
            if (string.Equals(titles[i], title, StringComparison.Ordinal)) return i;
        return -1;
    }

    private static async Task WalkFoldersDetailsFolderSizeAsync(FoldersWindow window)
    {
        await window.ShowToolForReviewAsync("files");
        await window.SelectForReviewAsync(SampleFolder.EmptyFolderName);
        if (await window.DetailsFolderSizeForReviewAsync(TimeSpan.FromSeconds(20)) is null)
            throw new InvalidOperationException("The pane of a folder selected in Files showed no size after the measure.");
    }

    private static async Task WalkFoldersDetailsMapItemAsync(FoldersWindow window)
    {
        if (!await window.PropertiesEditorPresentForReviewAsync())
            throw new InvalidOperationException("The pane of a file item selected in Map holds no Edit button.");
    }
}
