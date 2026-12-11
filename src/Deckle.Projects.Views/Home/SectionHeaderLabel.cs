using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Projects.Views;

internal sealed class SectionHeaderLabel : StackPanel
{
    private readonly TextBlock _title;
    private readonly TextBlock _count;

    public SectionHeaderLabel()
    {
        Orientation = Orientation.Horizontal;
        Spacing = 8;

        _title = new TextBlock
        {
            Style = (Style)Application.Current.Resources["SubtitleTextBlockStyle"],
            VerticalAlignment = VerticalAlignment.Center,
        };
        _count = Themed.Text("TextFillColorTertiaryBrush", "BodyTextBlockStyle");
        _count.VerticalAlignment = VerticalAlignment.Center;
        Children.Add(_title);
        Children.Add(_count);
    }

    public void Set(string title, int count)
    {
        _title.Text = title;
        _count.Text = count.ToString(ProjectsText.Culture);
    }
}
