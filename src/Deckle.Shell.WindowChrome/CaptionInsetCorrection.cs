using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Shell.WindowChrome;

public static class CaptionInsetCorrection
{
    public static void Attach(TitleBar titleBar, AppWindow appWindow)
    {
        XamlRoot? subscribedRoot = null;

        void OnRootChanged(XamlRoot sender, XamlRootChangedEventArgs args) =>
            Correct(titleBar, appWindow);

        void Unsubscribe()
        {
            if (subscribedRoot is null) return;
            subscribedRoot.Changed -= OnRootChanged;
            subscribedRoot = null;
        }

        titleBar.Loaded += (_, _) =>
        {
            Correct(titleBar, appWindow);
            Unsubscribe();
            if (titleBar.XamlRoot is { } root)
            {
                root.Changed += OnRootChanged;
                subscribedRoot = root;
            }
        };
        titleBar.Unloaded += (_, _) => Unsubscribe();
    }

    private static void Correct(TitleBar titleBar, AppWindow appWindow)
    {
        if (VisualTreeHelper.GetChildrenCount(titleBar) == 0 ||
            VisualTreeHelper.GetChild(titleBar, 0) is not Grid layoutRoot ||
            layoutRoot.ColumnDefinitions.Count < 2)
        {
            return;
        }

        double scale = titleBar.XamlRoot?.RasterizationScale ?? 1.0;
        if (scale <= 0) return;

        bool leftToRight = layoutRoot.FlowDirection == FlowDirection.LeftToRight;
        double leftDips = (leftToRight ? appWindow.TitleBar.LeftInset
                                       : appWindow.TitleBar.RightInset) / scale;
        double rightDips = (leftToRight ? appWindow.TitleBar.RightInset
                                        : appWindow.TitleBar.LeftInset) / scale;

        layoutRoot.ColumnDefinitions[0].Width = new GridLength(leftDips);
        layoutRoot.ColumnDefinitions[^1].Width = new GridLength(rightDips);
    }
}
