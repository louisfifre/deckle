using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Projects.Views;

internal sealed class ScriptMenuErrorNotice : UserControl
{
    private readonly TextBlock _lines;

    public ScriptMenuErrorNotice()
    {
        TextBlock title = Themed.Text("TextFillColorPrimaryBrush", "BodyStrongTextBlockStyle");
        title.Text = ProjectsText.Get("Pinned_MenuError");

        _lines = Themed.Text("TextFillColorSecondaryBrush", "CaptionTextBlockStyle");
        _lines.FontFamily = new FontFamily("Consolas");
        _lines.TextWrapping = TextWrapping.Wrap;
        _lines.IsTextSelectionEnabled = true;

        Content = new StackPanel { Spacing = 4, Children = { title, _lines } };
    }

    public string Lines => _lines.Text;

    public void Show(string lastLines)
    {
        _lines.Text = lastLines.Trim();
        _lines.Visibility = string.IsNullOrWhiteSpace(lastLines) ? Visibility.Collapsed : Visibility.Visible;
    }
}
