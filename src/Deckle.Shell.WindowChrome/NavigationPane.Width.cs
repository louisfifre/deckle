using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Shell.WindowChrome;

// The open pane as wide as its longest label (NavigationPaneWidth). Every
// window with a navigation calls it once its items carry their labels, and
// again each time it rebuilds them, since a new label can be the longest.
public sealed partial class NavigationPane
{
    /// <summary>Sets <paramref name="nav"/>'s open width to its longest label.
    /// <paramref name="besideLabel"/> gives the room an item's content takes
    /// beside its text: a badge, a "..." button, an icon drawn in the
    /// content.</summary>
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

    // The text of an item: its content when it is a string, else the first
    // TextBlock of the content a window built.
    private static string? LabelOf(object? content) => content switch
    {
        string text => text,
        TextBlock block => block.Text,
        Panel panel => panel.Children.Select(LabelOf).FirstOrDefault(text => !string.IsNullOrEmpty(text)),
        _ => null,
    };

    // The item text renders in the control's 14 px body font, the one
    // BodyTextBlockStyle carries; measured unconstrained, it gives the width
    // the label needs on one line.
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
