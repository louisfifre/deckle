using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Shell.WindowChrome;

public sealed partial class NavigationPane
{
    public static void FitToLabels(NavigationView nav, Func<NavigationViewItem, double>? besideLabel = null)
    {
        var rows = new List<NavigationPaneWidth.Row>();
        Collect(nav.MenuItems, 0);
        Collect(nav.FooterMenuItems, 0);
        nav.OpenPaneLength = NavigationPaneWidth.Of(rows, nav.CompactPaneLength);

        void Collect(IList<object> items, int depth)
        {
            foreach (NavigationViewItem item in items.OfType<NavigationViewItem>())
            {
                double label = MeasureLabel(LabelOf(item.Content)) + (besideLabel?.Invoke(item) ?? 0);
                rows.Add(new(depth, item.Icon is not null, item.MenuItems.Count > 0, label));
                Collect(item.MenuItems, depth + 1);
            }
        }
    }

    private static string? LabelOf(object? content) => content switch
    {
        string text => text,
        TextBlock block => block.Text,
        Panel panel => panel.Children.Select(LabelOf).FirstOrDefault(text => !string.IsNullOrEmpty(text)),
        _ => null,
    };

    private static double MeasureLabel(string? text)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        var probe = new TextBlock
        {
            Text = text,
            Style = Application.Current.Resources["BodyTextBlockStyle"] as Style,
        };
        probe.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
        return Math.Ceiling(probe.DesiredSize.Width);
    }
}
