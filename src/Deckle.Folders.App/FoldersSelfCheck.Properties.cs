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
        Require(await window.AddPropertyForReviewAsync("Seen") is null, "The property Seen was not created.");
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
    }
}
