using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Projects.Views;

internal sealed class MoreTile : Button
{
    public MoreTile(CardGridPlan plan, string categoryName, Action open)
    {
        Content = new TextBlock { Text = plan.MoreText, Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"] };
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;
        HorizontalContentAlignment = HorizontalAlignment.Center;
        VerticalContentAlignment = VerticalAlignment.Center;
        MinHeight = (double)Application.Current.Resources["ProjectsCardMinHeight"];
        CornerRadius = (Microsoft.UI.Xaml.CornerRadius)Application.Current.Resources["OverlayCornerRadius"];
        AutomationProperties.SetName(this, ProjectsText.Format("Home_MoreTile_Format", plan.MoreCount, categoryName));
        Click += (_, _) => open();
    }
}
