using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Paste.Views;

public sealed partial class PasteWindow
{
    private readonly PasteFolderStore _folderStore;

    private void ShowFolder() => ShowFolder(_folderStore.Folder);

    private void ShowFolder(string? folder)
    {
        string shown = string.IsNullOrEmpty(folder) ? PasteText.Get("Paste_Folder_None") : folder;
        FolderPath.Text = shown;
        ToolTipService.SetToolTip(FolderPath, string.IsNullOrEmpty(folder) ? null : folder);
        AutomationProperties.SetName(FolderPath, PasteText.Format("Paste_Folder_Announce_Format", shown));
    }

    private async void OnChooseFolderClick(object sender, RoutedEventArgs e)
    {
        string? chosen;
        try
        {
            var picker = new Microsoft.Windows.Storage.Pickers.FolderPicker(AppWindow.Id)
            {
                SuggestedStartLocation = Microsoft.Windows.Storage.Pickers.PickerLocationId.DocumentsLibrary,
            };
            var result = await picker.PickSingleFolderAsync();
            chosen = result?.Path;
        }
        catch (Exception ex)
        {
            PasteWindowLog.FolderPickerFailed(ex);
            AddPaste([PasteEntry.Problem(PasteEntryKind.FolderNotChanged, PasteText.Get("Paste_Error_PickerFailed"))]);
            return;
        }
        if (string.IsNullOrEmpty(chosen)) return;

        bool persisted = _folderStore.SetFolder(chosen);
        ShowFolder();
        if (!persisted)
            AddPaste([PasteEntry.Problem(PasteEntryKind.FolderNotRemembered, PasteText.Get("Paste_Error_FolderNotSaved"))]);
        PasteZone.Focus(FocusState.Programmatic);
    }
}
