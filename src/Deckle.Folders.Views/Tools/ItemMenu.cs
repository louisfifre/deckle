using Microsoft.UI.Xaml.Controls;

namespace Deckle.Folders.Views;

// What the menu of one item does, handed over by the tool that shows the
// item: Files and Media each know what opening, showing in File Explorer,
// moving to the bin and marking mean for their own items.
//
// IsFile is false for a folder, which takes no mark: the menu then stops
// before the separator. CanClear is true when a selected file carries a mark,
// so Clear mark shows only when there is one to clear. RenameByDate is null
// unless the selection holds a photo: the entry shows only then.
internal sealed record ItemMenuCommands(
    bool IsFile,
    bool CanClear,
    Action Open,
    Action ShowInFolder,
    Action Recycle,
    Action<FileMark> Mark,
    Action? RenameByDate = null);

// The one menu of an item (spec, "Moving among folders" 10 and "Looking at
// files" 6): the right click, the menu key, Shift+F10 and the button of three
// dots all show what is built here, so they cannot differ. Built when it is
// asked for, since which entries show depends on the selection at that moment.
internal static class ItemMenu
{
    public static MenuFlyout Build(ItemMenuCommands commands)
    {
        var flyout = new MenuFlyout();
        flyout.Items.Add(Entry("Files_Menu_Open", FoldersGlyphs.OpenItem, commands.Open));
        flyout.Items.Add(Entry("Files_ShowInFolder", FoldersGlyphs.ShowInFolder, commands.ShowInFolder));
        flyout.Items.Add(Entry("Files_Recycle", FoldersGlyphs.RecycleBin, commands.Recycle));
        if (!commands.IsFile) return flyout;

        flyout.Items.Add(new MenuFlyoutSeparator());
        flyout.Items.Add(Entry("Marks_Keep", PhotoGlyphs.Keep, () => commands.Mark(FileMark.Keep)));
        flyout.Items.Add(Entry("Marks_Delete", PhotoGlyphs.Delete, () => commands.Mark(FileMark.Delete)));
        if (commands.CanClear)
            flyout.Items.Add(Entry("Marks_Clear", FoldersGlyphs.ClearMark, () => commands.Mark(FileMark.None)));
        if (commands.RenameByDate is { } rename)
        {
            flyout.Items.Add(new MenuFlyoutSeparator());
            flyout.Items.Add(Entry("Photos_Menu_RenameByDate", FoldersGlyphs.RenameItem, rename));
        }
        return flyout;
    }

    private static MenuFlyoutItem Entry(string textKey, string glyph, Action run)
    {
        var item = new MenuFlyoutItem
        {
            Text = FoldersText.Get(textKey),
            Icon = new FontIcon { Glyph = glyph },
        };
        item.Click += (_, _) => run();
        return item;
    }
}
