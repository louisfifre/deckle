using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Folders.Views;

internal static class FolderGroupDialog
{
    public static async Task<string?> AskAsync(
        XamlRoot xamlRoot, string? current, Func<string, bool> isTaken, Action<ContentDialog>? shown = null)
    {
        bool renaming = current is not null;
        var box = new TextBox
        {
            Header = FoldersText.Get("GroupDialog_Name"),
            Text = current ?? "",
        };
        var taken = new TextBlock
        {
            Text = FoldersText.Get("GroupDialog_Taken"),
            Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
            Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
            TextWrapping = TextWrapping.Wrap,
            Visibility = Visibility.Collapsed,
        };
        var dialog = new ContentDialog
        {
            XamlRoot = xamlRoot,
            Style = (Style)Application.Current.Resources["DefaultContentDialogStyle"],
            Title = FoldersText.Get(renaming ? "GroupDialog_RenameTitle" : "GroupDialog_NewTitle"),
            Content = new StackPanel { Spacing = 8, Children = { box, taken } },
            PrimaryButtonText = FoldersText.Get(renaming ? "GroupDialog_Save" : "GroupDialog_Create"),
            CloseButtonText = FoldersText.Get("GroupDialog_Cancel"),
            DefaultButton = ContentDialogButton.Primary,
        };

        void Refresh()
        {
            string name = box.Text.Trim();
            bool isNameTaken = name.Length > 0 && isTaken(name);
            taken.Visibility = isNameTaken ? Visibility.Visible : Visibility.Collapsed;
            dialog.IsPrimaryButtonEnabled = name.Length > 0 && !isNameTaken;
        }
        box.TextChanged += (_, _) => Refresh();
        Refresh();

        dialog.Opened += (_, _) =>
        {
            box.Focus(FocusState.Programmatic);
            box.SelectAll();
            shown?.Invoke(dialog);
        };

        ContentDialogResult result = await dialog.ShowAsync();
        return result == ContentDialogResult.Primary ? box.Text.Trim() : null;
    }
}
