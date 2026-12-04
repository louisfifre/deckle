using Deckle.Core;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Browser.Views;

public sealed partial class BrowserWindow
{
    private void ConfigureAppTitleBar()
    {
        ExtendsContentIntoTitleBar = true;
        AppTitleStrip.Visibility = Visibility.Visible;
        SetTitleBar(AppTitleStrip);
        AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Standard;
        RootGrid.Loaded += (_, _) => MeasureAppTitleStrip();
    }

    private void MeasureAppTitleStrip()
    {
        int height = AppWindow.TitleBar.Height;
        if (height <= 0) return;
        AppTitleStrip.Height = height / Dpi.ScaleOf(NativeMethods.GetDpiForWindow(_hwnd));
    }

    public double AppTitleStripHeightForReview => AppTitleStrip.Visibility == Visibility.Visible ? AppTitleStrip.ActualHeight : 0;

    public int AppTitleStripTextCountForReview
    {
        get
        {
            int count = 0;
            var pending = new Stack<DependencyObject>();
            pending.Push(AppTitleStrip);
            while (pending.Count > 0)
            {
                DependencyObject node = pending.Pop();
                if (node is Microsoft.UI.Xaml.Controls.TextBlock or Microsoft.UI.Xaml.Controls.Image or Microsoft.UI.Xaml.Controls.FontIcon) count++;
                for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++) pending.Push(VisualTreeHelper.GetChild(node, i));
            }
            return count;
        }
    }
}
