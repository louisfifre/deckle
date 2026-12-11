using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Deckle.Localization;

namespace Deckle.Catalog;

public sealed record ConfirmationRequest(string Title, string Body, string PrimaryVerb, bool IsDestructive = false)
{
    public ContentDialogButton DefaultButton =>
        IsDestructive ? ContentDialogButton.Close : ContentDialogButton.Primary;
}

public static class ConfirmationService
{
    public static async Task<bool> RequestAsync(XamlRoot root, ConfirmationRequest request)
    {
        var dialog = new ContentDialog
        {
            Title = request.Title,
            Content = new TextBlock
            {
                TextWrapping = TextWrapping.Wrap,
                Text = request.Body
            },
            PrimaryButtonText = request.PrimaryVerb,
            CloseButtonText = Loc.Get("Common_Cancel"),
            DefaultButton = request.DefaultButton,
            XamlRoot = root
        };

        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }
}
