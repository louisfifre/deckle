using Microsoft.UI.Xaml;

namespace Deckle.Folders.Views;

internal static class SelectionDetails
{
    private static readonly Lazy<SelectionTexts> Texts = new(() => new SelectionTexts(
        FoldersText.Get("Files_Selection_Items_One_Format"),
        FoldersText.Get("Files_Selection_Items_Many_Format"),
        FoldersText.Get("Files_Selection_Folders_One_Format"),
        FoldersText.Get("Files_Selection_Folders_Many_Format"),
        FoldersText.Get("Files_Selection_Files_One_Format"),
        FoldersText.Get("Files_Selection_Files_Many_Format"),
        FoldersText.Get("Files_Summary_Separator"),
        FoldersText.Get("Files_Selection_Size_WithoutFolders_Format")));

    public static UIElement For(IReadOnlyList<FolderEntry> entries, string folder)
    {
        SelectionWording wording = SelectionSummary.Of(entries).Describe(Texts.Value, FoldersText.Culture);
        DetailsSheet sheet = new DetailsSheet(wording.Kinds, wording.Title)
            .Section(
                FoldersText.Get("Details_Section"),
                (FoldersText.Get("Details_Size"), wording.Size),
                (FoldersText.Get("Details_Location"), folder));

        var editor = new PropertiesEditor(FoldersToolCatalog.ItemProperties, FoldersToolCatalog.MarkQueue, [.. entries.Select(e => e.Path)]);
        editor.Attach(sheet);
        editor.PlaceSection(sheet);
        _ = editor.LoadAsync();
        return sheet.Element;
    }
}
