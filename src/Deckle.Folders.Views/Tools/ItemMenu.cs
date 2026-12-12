using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Folders.Views;

// What the menu of one item does, handed over by the tool that shows the
// item: Files and Media each know what opening, showing in File Explorer,
// moving to the bin and marking mean for their own items.
//
// IsFile is false for a folder, which takes no mark: the menu then stops
// before the separator. CanClear is true when a selected file carries a mark,
// so Clear mark shows only when there is one to clear. RenameByDate is null
// unless the selection holds a photo: the entry shows only then. Recycle is
// null for an item that must not be sent to the bin from its menu (a server of
// the map, which is a few lines of a configuration file shared with others):
// the entry is then left out.
internal sealed record ItemMenuCommands(
    bool IsFile,
    bool CanClear,
    Action Open,
    Action ShowInFolder,
    Action? Recycle,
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
        if (commands.Recycle is { } recycle)
            flyout.Items.Add(Entry("Files_Recycle", FoldersGlyphs.RecycleBin, recycle));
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

    // The key of each entry of a menu, top to bottom, "-" for a separator: what
    // the self-check compares between tools, since the keys do not change with
    // the language.
    internal static IReadOnlyList<string> Keys(MenuFlyout flyout) =>
        [.. flyout.Items.Select(i => i is MenuFlyoutItem item ? AutomationProperties.GetAutomationId(item) : "-")];

    // Runs the entry of that key as a click on it does, for the self-check;
    // false when the menu has none.
    internal static bool Invoke(MenuFlyout flyout, string key)
    {
        MenuFlyoutItem? item = flyout.Items.OfType<MenuFlyoutItem>()
            .FirstOrDefault(i => AutomationProperties.GetAutomationId(i) == key);
        if (item?.Tag is not Action run) return false;
        run();
        return true;
    }

    private static MenuFlyoutItem Entry(string textKey, string glyph, Action run)
    {
        var item = new MenuFlyoutItem
        {
            Text = FoldersText.Get(textKey),
            Icon = new FontIcon { Glyph = glyph },
            Tag = run,
        };
        AutomationProperties.SetAutomationId(item, textKey);
        item.Click += (_, _) => run();
        return item;
    }
}
