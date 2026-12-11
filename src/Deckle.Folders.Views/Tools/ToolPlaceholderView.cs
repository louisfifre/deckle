using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Folders.Views;

internal sealed class ToolPlaceholderView : IFoldersToolView
{
    public ToolPlaceholderView(IFoldersTool tool)
    {
        var panel = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Spacing = 8,
        };
        panel.Children.Add(new FontIcon
        {
            Glyph = tool.Glyph,
            FontSize = 32,
            Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
        });
        panel.Children.Add(new TextBlock
        {
            Text = tool.Name,
            Style = (Style)Application.Current.Resources["SubtitleTextBlockStyle"],
            HorizontalAlignment = HorizontalAlignment.Center,
        });
        panel.Children.Add(new TextBlock
        {
            Text = FoldersText.Get("Tool_Placeholder"),
            Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
            HorizontalAlignment = HorizontalAlignment.Center,
        });
        Content = panel;
    }

    public FrameworkElement Content { get; }

    public Task ShowAsync(FolderPlace place, string? selection, CancellationToken cancellation) => Task.CompletedTask;
}
