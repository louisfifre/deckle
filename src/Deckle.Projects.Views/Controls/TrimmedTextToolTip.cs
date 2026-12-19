using Microsoft.UI.Xaml.Controls;

namespace Deckle.Projects.Views;

internal static class TrimmedTextToolTip
{
    public static void Attach(TextBlock text)
    {
        text.IsTextTrimmedChanged += (sender, _) => Update((TextBlock)sender);
        text.RegisterPropertyChangedCallback(TextBlock.TextProperty, (sender, _) => Update((TextBlock)sender));
        Update(text);
    }

    private static void Update(TextBlock text) =>
        ToolTipService.SetToolTip(text, text.IsTextTrimmed ? text.Text : null);
}
