using Microsoft.UI.Xaml;
using Deckle.FolderMap;

namespace Deckle.Folders.Views;

// What the details panel holds for a file or a folder of the list (spec,
// Looking at files 7 to 9), in one order in every mode: its size, the date it
// was last changed and where it is (board 12.1); then its header when the file
// declares one; then the first group, the properties that have a value
// (PropertiesEditor, which also holds Edit at the top of the panel); then the
// groups of the type of the file (a song's); then, last, its Links. The kind reads as File Explorer names a type it knows
// nothing more of ("PDF File"); the names Windows gives each registered type
// come with the real file icons, behind the same seam.
//
// The panel opens at once with its size, date and place, which the listing
// already holds. The rest is read off the UI thread, up to 64 KB of the file
// for its header, and joins the panel, in its order, when it is read; a panel
// the person has already left stays as it was (the token).
internal static class FileDetails
{
    // The panel of a selected file or folder. folder is the folder the tool
    // shows, the one Map would map; the host holds the inventory Map read of it,
    // if it did.
    public static UIElement For(FolderEntry entry, string folder, IFoldersToolHost host, CancellationToken cancellation)
    {
        FolderSizeCell? size = entry.IsFolder ? new FolderSizeCell() : null;
        DetailsSheet sheet = Sheet(entry, size);
        var editor = new PropertiesEditor(FoldersToolCatalog.ItemProperties, FoldersToolCatalog.MarkQueue, [entry.Path]);
        editor.Attach(sheet);
        if (size is not null) _ = ShowFolderSizeAsync(size, entry.Path, cancellation);
        _ = FillAsync(sheet, editor, entry, folder, host, cancellation);
        return sheet.Element;
    }

    // The first part, for every file and folder: its kind, its name, and its
    // size, date and place. A folder's size is a grey shape until it is known.
    public static DetailsSheet Sheet(FolderEntry entry, FolderSizeCell? folderSize = null) =>
        new DetailsSheet(Kind(entry), entry.Name)
            .RowsSection(
                FoldersText.Get("Details_Section"),
                (FoldersText.Get("Details_Size"), folderSize?.Element ?? FileValue(entry.Size is long bytes ? EntryFormat.Size(bytes, FoldersText.Culture) : null)),
                (FoldersText.Get("Details_Modified"), FileValue(EntryFormat.Date(entry.Modified, FoldersText.Culture))),
                (FoldersText.Get("Details_Location"), FileValue(System.IO.Path.GetDirectoryName(entry.Path))));

    private static UIElement? FileValue(string? text) => text is null ? null : new Microsoft.UI.Xaml.Controls.TextBlock
    {
        Text = text,
        Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
        TextWrapping = TextWrapping.Wrap,
        IsTextSelectionEnabled = true,
    };

    // The folder's size: the one measured already in this session, else
    // measured in the background (the same analysis as Sizes); the shape
    // stays while it is not known, and when the pane is left.
    private static async Task ShowFolderSizeAsync(FolderSizeCell cell, string path, CancellationToken cancellation)
    {
        try
        {
            long? bytes = await FolderSizes.MeasureAsync(path, cancellation);
            if (bytes is long known && !cancellation.IsCancellationRequested) cell.Show(known);
        }
        catch (OperationCanceledException)
        {
        }
    }

    // Also the first part of a large row's line (FileRow.Summary).
    public static string Kind(FolderEntry entry)
    {
        if (entry.IsFolder) return FoldersText.Get("Kind_Folder");
        return EntryFormat.TypeExtension(entry.Name) is { } extension
            ? FoldersText.Format("Kind_File_Format", extension)
            : FoldersText.Get("Kind_File");
    }

    private static async Task FillAsync(
        DetailsSheet sheet, PropertiesEditor editor, FolderEntry entry, string folder, IFoldersToolHost host, CancellationToken cancellation)
    {
        string path = entry.Path;

        // A folder has no header, song or links to read: only its properties.
        FileReading reading = FileReading.None;
        if (!entry.IsFolder)
        {
            try
            {
                reading = await Task.Run(() => FileReading.ReadAsync(path, folder, cancellation), cancellation);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
        if (cancellation.IsCancellationRequested) return;

        // The inventory is the window's, read on the UI thread, at the moment the
        // panel is completed: Map may have built it while the file was read.
        MapInventory? map = reading.ListsLinks ? host.RememberedMap(folder) : null;

        FileDetailsSections.AddHeader(sheet, reading.Header);
        editor.PlaceSection(sheet);
        FileDetailsSections.AddSong(sheet, reading.Song, editor);
        FileDetailsSections.AddLinks(sheet, path, reading.Cites, map);
        await editor.LoadAsync();
    }
}
