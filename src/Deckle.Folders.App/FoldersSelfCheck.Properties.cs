using Deckle.Folders;
using Deckle.Folders.Views;

namespace Deckle.Folders.App;

internal static partial class FoldersSelfCheck
{
    private static async Task WalkFoldersPropertiesAsync(FoldersWindow window)
    {
        static void Require(bool holds, string what)
        {
            if (!holds) throw new InvalidOperationException(what);
        }

        await window.SelectForReviewAsync(SampleFolder.PdfFileName);

        await window.SetPropertiesEditForReviewAsync(true);
        Require((await window.PropertiesTextsForReviewAsync()).Contains("Tags"),
            "Edit did not show the empty property Tags.");
        await window.AddLabelForReviewAsync("Tags", "sample");
        await window.SetPropertiesEditForReviewAsync(false);
        Require((await window.PropertiesTextsForReviewAsync()).Contains("sample"),
            "The tag \"sample\" did not show after leaving Edit.");

        await window.SetPropertiesEditForReviewAsync(true);
        Require(!string.IsNullOrEmpty(await window.AddPropertyForReviewAsync("  ")), "An empty property name was not refused in words.");
        Require(!string.IsNullOrEmpty(await window.AddPropertyForReviewAsync("tags")), "A built-in property name was not refused in words.");
        string? seenRefused = await window.AddPropertyForReviewAsync("Seen");
        Require(seenRefused is null, $"The property Seen was not created: {seenRefused}");
        Require(!string.IsNullOrEmpty(await window.AddPropertyForReviewAsync("seen")), "A name already taken was not refused in words.");
        await window.SetPropertiesEditForReviewAsync(false);

        await window.SelectForReviewAsync("Tarifs-2026.pdf");
        await window.SetPropertiesEditForReviewAsync(true);
        Require((await window.PropertiesTextsForReviewAsync()).Contains("Seen"), "The property Seen was not offered on another file.");
        await window.SetPropertiesEditForReviewAsync(false);

        await window.SelectForReviewAsync("Tarifs-2026.pdf");
        await window.SetPropertiesEditForReviewAsync(true);
        await window.PressMarkForReviewAsync(FileMark.Keep);
        await window.SetPropertiesEditForReviewAsync(false);
        Require((await window.PropertiesTextsForReviewAsync()).Contains("Keep"), "The mark Keep did not show after leaving Edit.");
        await FilesReview.RequireMarkWordAsync(window, "Tarifs-2026.pdf", FileMark.Keep);
        await window.SetPropertiesEditForReviewAsync(true);
        await window.PressMarkForReviewAsync(FileMark.Keep);
        await window.SetPropertiesEditForReviewAsync(false);
        Require(!(await window.PropertiesTextsForReviewAsync()).Contains("Keep"), "Pressing Keep again did not clear the mark.");
        await FilesReview.RequireMarkWordAsync(window, "Tarifs-2026.pdf", FileMark.None);

        await FilesReview.SelectAsync(window, "Tarifs-2026.pdf", "notes-2023.zip");
        await window.SetPropertiesEditForReviewAsync(true);
        Require((await window.PropertiesTextsForReviewAsync()).Contains("Select one item to write its description"),
            "The description of several items did not say to select one item.");
        await window.AddLabelForReviewAsync("Tags", "both");
        await window.SetPropertiesEditForReviewAsync(false);
        await window.SelectForReviewAsync("Tarifs-2026.pdf");
        Require((await window.PropertiesTextsForReviewAsync()).Contains("both"), "The tag given to two items is missing on the first.");
        await window.SelectForReviewAsync("notes-2023.zip");
        Require((await window.PropertiesTextsForReviewAsync()).Contains("both"), "The tag given to two items is missing on the second.");

        await WalkFoldersDetailsFolderSizeAsync(window);
        await WalkFoldersEditGesturesAsync(window);
        await WalkFoldersLabelsAsync(window);
    }

    private static async Task WalkFoldersEditGesturesAsync(FoldersWindow window)
    {
        static void Require(bool holds, string what)
        {
            if (!holds) throw new InvalidOperationException(what);
        }

        await window.ShowToolForReviewAsync("files");
        await window.SelectForReviewAsync("Tarifs-2026.pdf");

        const string byFocus = "Plan tarifaire de la saison";
        const string byKeys = "Plan tarifaire révisé";
        await window.SetPropertiesEditForReviewAsync(true);
        await window.TypeDescriptionForReviewAsync(byFocus, ctrlEnter: false);
        Require(await window.StoredDescriptionForReviewAsync() == byFocus, "The description was not saved when its box lost focus.");
        await window.SetPropertiesEditForReviewAsync(false);
        Require((await window.PropertiesTextsForReviewAsync()).Contains(byFocus), "The description saved on focus loss did not show after leaving Edit.");

        await window.SetPropertiesEditForReviewAsync(true);
        await window.TypeDescriptionForReviewAsync(byKeys, ctrlEnter: true);
        Require(await window.StoredDescriptionForReviewAsync() == byKeys, "The description was not saved on Ctrl+Enter.");
        await window.SetPropertiesEditForReviewAsync(false);
        Require((await window.PropertiesTextsForReviewAsync()).Contains(byKeys), "The description saved on Ctrl+Enter did not show after leaving Edit.");

        await window.SetPropertiesEditForReviewAsync(true);
        Require(await window.RemoveLabelChipForReviewAsync("both"), "The remove button of the chip \"both\" did not take the label off.");
        await window.SetPropertiesEditForReviewAsync(false);
        Require(!(await window.PropertiesTextsForReviewAsync()).Contains("both"), "The tag \"both\" still showed after its chip was removed.");
        await window.SetPropertiesEditForReviewAsync(true);
        await window.AddLabelForReviewAsync("Tags", "both");

        Require(await window.PressEscapeForReviewAsync(), "Esc did not leave Edit.");
        Require(!await window.PropertiesEditingForReviewAsync(), "The pane stayed in Edit after Esc.");
        Require((await window.PropertiesTextsForReviewAsync()).Contains("both"), "The tag \"both\" given back did not show after Esc left Edit.");
        Require(!await window.PressEscapeForReviewAsync(), "Esc did something while Edit was off.");

        await window.SetPropertiesEditForReviewAsync(true);
        await window.TypeDescriptionForReviewAsync("", ctrlEnter: true);
        await window.SetPropertiesEditForReviewAsync(false);
        Require(await window.StoredDescriptionForReviewAsync() == "", "The description was not cleared at the end of the Edit gestures.");

        await window.SelectForReviewAsync("Tarifs-2026.pdf");
    }

    private static async Task WalkFoldersLabelsAsync(FoldersWindow window)
    {
        static void Require(bool holds, string what)
        {
            if (!holds) throw new InvalidOperationException(what);
        }

        await window.ShowToolForReviewAsync("files");
        await FilesReview.GroupByPropertyAsync(window, "Tags", "Folders · 4", "both · 2", "sample · 1", "No tags · 2");
        Require(window.GroupPropertiesForReview.Contains("Seen"), "The Group menu does not offer the property Seen.");
        await FilesReview.GroupByPropertyAsync(window, "Seen", "Folders · 4", "No seen · 5");
        window.ChooseGroupForReview(FileGrouping.None);

        Require(window.FilterLabelsForReview.Select(p => p.Property).SequenceEqual(["Tags"]),
            "The Filter does not offer Tags alone, with labels (Seen has none).");
        Require(window.FilterLabelsForReview[0].Labels.Select(l => l.Label).SequenceEqual(["both", "sample"]),
            "The Filter does not offer the tags both and sample.");
        await FilesReview.FilterByLabelAsync(window, "Tags", "sample", true, 5);
        await FilesReview.FilterByLabelAsync(window, "Tags", "both", true, 7);
        await FilesReview.FilterByLabelAsync(window, "Tags", "both", false, 5);
        await FilesReview.FilterByLabelAsync(window, "Tags", "sample", false, 9);
    }

    private static async Task WalkFoldersEditMarkInMediaAsync(FoldersWindow window)
    {
        static void Require(bool holds, string what)
        {
            if (!holds) throw new InvalidOperationException(what);
        }

        const string photo = "DSC_0205.JPG";
        await window.ShowToolForReviewAsync("files");
        await window.SelectForReviewAsync(photo);
        await window.SetPropertiesEditForReviewAsync(true);
        await window.PressMarkForReviewAsync(FileMark.Keep);
        await window.SetPropertiesEditForReviewAsync(false);
        await window.ShowToolForReviewAsync("photos");
        Require(await PhotosReview.MarkSignShownAsync(window, photo, FileMark.Keep),
            $"The tile of {photo} shows no Keep sign in Media after Keep was set in Edit.");

        await window.ShowToolForReviewAsync("files");
        await window.SelectForReviewAsync(photo);
        await window.SetPropertiesEditForReviewAsync(true);
        await window.PressMarkForReviewAsync(FileMark.Keep);
        await window.SetPropertiesEditForReviewAsync(false);
        await window.ShowToolForReviewAsync("photos");
        Require(await PhotosReview.MarkSignShownAsync(window, photo, FileMark.None),
            $"The tile of {photo} still shows a sign in Media after the mark was released in Edit.");
    }
}
