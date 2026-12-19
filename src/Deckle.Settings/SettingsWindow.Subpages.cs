using Deckle.Diagnostics;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Navigation;
using Windows.System;
using Deckle.Catalog;

namespace Deckle.Settings;

public sealed partial class SettingsWindow
{
    private void InitializeSubpages()
    {
        AppTitleBar.BackRequested += (_, _) => ReturnToRailPage();
        PageFrame.Navigated += OnPageFrameNavigated;
        Nav.ItemInvoked += OnNavItemInvoked;

        var back = new KeyboardAccelerator { Key = VirtualKey.Left, Modifiers = VirtualKeyModifiers.Menu };
        back.Invoked += (_, args) => args.Handled = ReturnToRailPage();
        RootGrid.KeyboardAccelerators.Add(back);
        RootGrid.KeyboardAcceleratorPlacementMode = KeyboardAcceleratorPlacementMode.Hidden;

        RootGrid.AddHandler(UIElement.PointerPressedEvent,
            new PointerEventHandler(OnRootMouseBackPressed), handledEventsToo: true);
    }

    private Type? RailPageType =>
        (Nav.SelectedItem as NavigationViewItem)?.Tag is string tag ? Type.GetType(tag) : null;

    private bool IsOnSubpage =>
        PageFrame.Content is not null && PageFrame.CurrentSourcePageType != RailPageType;

    public void OpenSubpage(Type pageType, object? parameter)
    {
        DeckleSettingsSource.Log.NavStartedDetail(pageType.Name);
        DeckleSettingsSource.NavClock.Restart();
        try
        {
            NavigationTransitionInfo transition = _suppressPageTransition
                ? new SuppressNavigationTransitionInfo()
                : new DrillInNavigationTransitionInfo();
            if (PageFrame.Navigate(pageType, parameter, transition))
            {
                DeckleSettingsSource.Log.NavCompletedDetail(
                    pageType.Name, DeckleSettingsSource.NavClock.ElapsedMilliseconds);
            }
            else
            {
                DeckleSettingsSource.Log.NavFailedFrameRejected();
                DeckleSettingsSource.Log.NavFailedFrameRejectedDetail(pageType.Name);
            }
        }
        catch (Exception ex)
        {
            DeckleSettingsSource.Log.NavFailedThrew(pageType.Name, ExceptionTypeName.Of(ex), ex.Message);
            DeckleSettingsSource.Log.NavStackTrace(ex.StackTrace ?? "(no stack)");
        }
    }

    private bool ReturnToRailPage()
    {
        if (!IsOnSubpage || RailPageType is not Type railPage) return false;

        IList<PageStackEntry> stack = PageFrame.BackStack;
        if (stack.Count > 0 && stack[^1].SourcePageType == railPage)
            PageFrame.GoBack();
        else
            PageFrame.Navigate(railPage, null, new EntranceNavigationTransitionInfo());
        return true;
    }

    private void OnPageFrameNavigated(object sender, NavigationEventArgs e)
    {
        DeckleSettingsSource.Log.PageOpened(e.SourcePageType?.Name ?? "unknown");
        bool onSubpage = IsOnSubpage;
        AppTitleBar.IsBackButtonVisible = onSubpage;
        AppTitleBar.IsBackButtonEnabled = onSubpage;
    }

    private void OnNavItemInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args)
    {
        if (ReferenceEquals(args.InvokedItemContainer, Nav.SelectedItem))
            ReturnToRailPage();
    }

    private void OnRootMouseBackPressed(object sender, PointerRoutedEventArgs e)
    {
        if (e.Pointer.PointerDeviceType != PointerDeviceType.Mouse) return;
        if (e.GetCurrentPoint(RootGrid).Properties.IsXButton1Pressed && ReturnToRailPage())
            e.Handled = true;
    }
}
