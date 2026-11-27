using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Projects.Views;

// The question asked before an action the script menu marks danger runs: it
// names the action and gives the script's own sentence. Any other action asks
// nothing here. Cancel, Escape and a closed window all run nothing, and Enter
// commits nothing (the default button is Cancel).
internal static class DangerConfirmation
{
    // True when the action may start: it is not marked danger, or the person
    // chose Run. With no root to show the dialog on, nothing runs.
    public static async Task<bool> AllowAsync(ProjectsContext context, XamlRoot? root, string projectId, ActionRef action)
    {
        ScriptMenuEntry? danger = await context.Workspace.DangerEntryAsync(projectId, action, CancellationToken.None);
        if (danger is null) return true;
        if (root is null) return false;

        var dialog = new ContentDialog
        {
            XamlRoot = root,
            Title = ProjectsText.Format("Danger_Title_Format", danger.Label),
            Content = new TextBlock
            {
                Text = danger.Confirmation ?? ProjectsText.Get("Danger_Body"),
                TextWrapping = TextWrapping.Wrap,
            },
            PrimaryButtonText = ProjectsText.Get("Danger_Run"),
            CloseButtonText = ProjectsText.Get("Danger_Cancel"),
            DefaultButton = ContentDialogButton.Close,
        };
        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }
}
