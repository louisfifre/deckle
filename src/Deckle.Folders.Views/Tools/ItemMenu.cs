using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Folders.Views;

internal sealed record ItemMenuCommands(
    bool IsFile,
    bool CanClear,
    Action Open,
    Action ShowInFolder,
    Action? Recycle,
    Action<FileMark> Mark,
    Action? RenameByDate = null);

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

    internal static IReadOnlyList<string> Keys(MenuFlyout flyout) =>
        [.. flyout.Items.Select(i => i is MenuFlyoutItem item ? AutomationProperties.GetAutomationId(item) : "-")];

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
