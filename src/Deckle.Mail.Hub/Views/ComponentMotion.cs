using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.UI.ViewManagement;

namespace Deckle.Mail.Hub;

// WinUI 3 keeps animating its controls when Windows "Animation effects" is off; nothing in the framework reads it.
internal static partial class ComponentMotion
{
    private static readonly UISettings Settings = new();

    public static bool IsEnabled
    {
        get
        {
            try { return Settings.AnimationsEnabled; }
            catch (Exception) { return true; }
        }
    }

    public static NavigationTransitionInfo PageTransition(bool suppress = false)
        => suppress || !IsEnabled ? new SuppressNavigationTransitionInfo() : new EntranceNavigationTransitionInfo();

    public static T Still<T>(T flyout) where T : FlyoutBase
    {
        flyout.AreOpenCloseAnimationsEnabled = IsEnabled;
        return flyout;
    }

    public static void Still(ListViewBase list)
    {
        if (!IsEnabled) list.ItemContainerTransitions = new TransitionCollection();
    }

    public static void Still(NavigationView navigation)
    {
        if (!IsEnabled) WhenLoaded(navigation, () => StillPaneOf(navigation));
    }

    private static void StillPaneOf(NavigationView navigation)
    {
        if (FindDescendant<SplitView>(navigation) is not { } pane) return;
        WhenLoaded(pane, () =>
        {
            if (VisualTreeHelper.GetChildrenCount(pane) > 0
                && VisualTreeHelper.GetChild(pane, 0) is FrameworkElement templateRoot)
                VisualStateManager.SetCustomVisualStateManager(templateRoot, new StatesWithoutTransitions());
        });
    }

    private static void WhenLoaded(FrameworkElement element, Action then)
    {
        if (element.IsLoaded)
        {
            then();
            return;
        }
        void OnLoaded(object sender, RoutedEventArgs e)
        {
            element.Loaded -= OnLoaded;
            then();
        }
        element.Loaded += OnLoaded;
    }

    private static T? FindDescendant<T>(DependencyObject node) where T : DependencyObject
    {
        int count = VisualTreeHelper.GetChildrenCount(node);
        for (int i = 0; i < count; i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(node, i);
            if (child is T found) return found;
            if (FindDescendant<T>(child) is { } deeper) return deeper;
        }
        return null;
    }

    private sealed partial class StatesWithoutTransitions : VisualStateManager
    {
        protected override bool GoToStateCore(Control control, FrameworkElement templateRoot, string stateName,
            VisualStateGroup group, VisualState state, bool useTransitions)
            => base.GoToStateCore(control, templateRoot, stateName, group, state, useTransitions: false);
    }
}
