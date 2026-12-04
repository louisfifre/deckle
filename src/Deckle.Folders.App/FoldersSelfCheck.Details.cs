using Deckle.Folders;
using Deckle.Folders.Views;

namespace Deckle.Folders.App;

// The self-check's walk of the one Details pane (spec, Looking at files 7, 10
// to 12; Giving labels and properties 1 to 3): every file, a photo or a Map
// item included, holds Edit and the properties group in the same order, and a
// folder shows its size once measured. Each step is the handler the click or
// the selection reaches.
internal static partial class FoldersSelfCheck
{
    // A photo selected in Media: Edit, the tag "sample", Edit left, the tag
    // shows; the properties group comes before the camera's. The tag is taken
    // off again so the counts of the labels' walk stay what it expects. Played
    // in the shoot's folder, in Media.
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

        // Edit leaves the camera's group in the pane, read-only, with its
        // caption; the caption goes with Edit.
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

    // A folder selected in Files shows its size once measured (the shape first
    // when the measure is not done).
    private static async Task WalkFoldersDetailsFolderSizeAsync(FoldersWindow window)
    {
        await window.ShowToolForReviewAsync("files");
        await window.SelectForReviewAsync(SampleFolder.EmptyFolderName);
        if (await window.DetailsFolderSizeForReviewAsync(TimeSpan.FromSeconds(20)) is null)
            throw new InvalidOperationException("The pane of a folder selected in Files showed no size after the measure.");
    }

    // A file item of Map selected: its pane holds Edit.
    private static async Task WalkFoldersDetailsMapItemAsync(FoldersWindow window)
    {
        if (!await window.PropertiesEditorPresentForReviewAsync())
            throw new InvalidOperationException("The pane of a file item selected in Map holds no Edit button.");
    }
}
