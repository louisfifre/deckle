using Deckle.Folders;
using Deckle.Folders.Views;

namespace Deckle.Folders.App;

// The self-check's walk of the properties of the Details pane (spec, Looking
// at files 10 to 12; Giving labels and properties 1 to 3), through the handlers
// the button Edit, a property's box and Add a property reach. No image: the
// walk checks what the pane shows. The sample's garden plan gets the tag
// "sample" and the property "Seen" is created, then offered on another file; the
// refusals of a property's name are read in words. It ends with the sample's
// "notes-2023.zip" selected and Edit left, as the states after it expect.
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

        // Add a property: refused in words when empty or when it is a built-in
        // name, created otherwise, and then offered on another file.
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

        // The mark in Edit: Keep pressed shows in the pane's reading and on the
        // file's row; pressed again it is released.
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

        // Several items selected: the description gives way to its sentence and
        // a label goes to every one of them.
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

    // The gestures of Edit that nothing above performs (spec, Looking at files
    // 10 to 12), through the handlers their controls reach. On the sample's
    // tariffs file, which carries the tag "both" by now. Ends with the file as
    // it was found, selected, Edit left, and the walk back in Files. The mark
    // set in Edit is played on the shoot of the photo walk, where Media lists
    // photos (WalkFoldersEditMarkInMediaAsync).
    private static async Task WalkFoldersEditGesturesAsync(FoldersWindow window)
    {
        static void Require(bool holds, string what)
        {
            if (!holds) throw new InvalidOperationException(what);
        }

        await window.ShowToolForReviewAsync("files");
        await window.SelectForReviewAsync("Tarifs-2026.pdf");

        // The description saves when its box loses focus and on Ctrl+Enter:
        // the store holds it while Edit is still on, and the pane reads it
        // after Edit is left.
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

        // The remove button of a label's chip takes the label off the item;
        // the label is given back, so the tags the later steps count stay.
        await window.SetPropertiesEditForReviewAsync(true);
        Require(await window.RemoveLabelChipForReviewAsync("both"), "The remove button of the chip \"both\" did not take the label off.");
        await window.SetPropertiesEditForReviewAsync(false);
        Require(!(await window.PropertiesTextsForReviewAsync()).Contains("both"), "The tag \"both\" still showed after its chip was removed.");
        await window.SetPropertiesEditForReviewAsync(true);
        await window.AddLabelForReviewAsync("Tags", "both");

        // Esc leaves Edit; with Edit off it does nothing.
        Require(await window.PressEscapeForReviewAsync(), "Esc did not leave Edit.");
        Require(!await window.PropertiesEditingForReviewAsync(), "The pane stayed in Edit after Esc.");
        Require((await window.PropertiesTextsForReviewAsync()).Contains("both"), "The tag \"both\" given back did not show after Esc left Edit.");
        Require(!await window.PressEscapeForReviewAsync(), "Esc did something while Edit was off.");

        // The description is cleared, as it was found.
        await window.SetPropertiesEditForReviewAsync(true);
        await window.TypeDescriptionForReviewAsync("", ctrlEnter: true);
        await window.SetPropertiesEditForReviewAsync(false);
        Require(await window.StoredDescriptionForReviewAsync() == "", "The description was not cleared at the end of the Edit gestures.");

        await window.SelectForReviewAsync("Tarifs-2026.pdf");
    }

    // The bar's Filter and Group by labels (spec, "Giving labels and
    // properties" 4), through the handlers their menus call. Three files of the
    // sample carry a tag after the walk above: "sample" on one, "both" on two.
    // Grouped by Tags there is a section per tag, the folders first and the
    // files with none last; the Filter offers the two tags under Tags, and
    // ticking "sample" leaves the four folders and that file. The walk puts
    // the grouping and the filter back.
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

    // A mark set in Edit shows in Media for the same file (spec, Looking at
    // files 10 to 12): the photo's tile carries the sign, and loses it when
    // the mark is released in Edit. Played in the shoot's folder with no mark
    // on the photo, from Files, then back in Media as it was found.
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
