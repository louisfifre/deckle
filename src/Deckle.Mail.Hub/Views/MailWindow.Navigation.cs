using Deckle.Diagnostics;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.System;

namespace Deckle.Mail.Hub;

public sealed partial class MailWindow
{
    private readonly MailHistory _history = new();

    private bool _suppressTransitions;

    public MailDestination? CurrentDestination => _history.Current;

    public FrameworkElement? CurrentPage => PageFrame.Content as FrameworkElement;

    public void Go(MailDestination destination)
    {
        if (_history.Current == destination) return;
        _history.Go(destination);
        Show(destination);
    }

    public void GoBack()
    {
        MailDestination? back = _history.Back(StillExists);
        if (back is not null) Show(back);
    }

    private void ShowFirstPage()
    {
        _history.Reset(MailDestination.Triage);
        Show(MailDestination.Triage);
    }

    private void Show(MailDestination destination)
    {
        Type page = destination.Page switch
        {
            MailPage.Triage or MailPage.Mailbox or MailPage.Alias => typeof(TriagePage),
            MailPage.Subject => typeof(SubjectPage),
            MailPage.Activity => typeof(ActivityPage),
            MailPage.Settings => typeof(MailSettingsPage),
            MailPage.MailboxSettings => typeof(MailboxSettingsPage),
            _ => typeof(AddMailboxPage),
        };

        var clock = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            NavigationTransitionInfo transition = ComponentMotion.PageTransition(suppress: _suppressTransitions);
            PageFrame.Navigate(page, new MailPageArgs(this, destination), transition);
            PageFrame.BackStack.Clear();
            DeckleMailHubSource.Log.PageShown(destination.Page.ToString(), clock.ElapsedMilliseconds);
        }
        catch (Exception ex)
        {
            DeckleMailHubSource.Log.NavigationFailed(destination.Page.ToString(), $"{ExceptionTypeName.Of(ex)}: {ex.Message}");
        }

        SyncRailSelection(destination);
        AppTitleBar.IsBackButtonEnabled = _history.CanGoBack;
    }

    private bool StillExists(MailDestination d) => d.Page switch
    {
        MailPage.Mailbox or MailPage.Alias or MailPage.MailboxSettings => Session.FindMailbox(d.MailboxId) is not null,
        MailPage.Subject => Session.FindSubject(d.SubjectId) is not null,
        _ => true,
    };

    private void OnNavItemInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args)
    {
        if (_syncingSelection) return;
        if (args.InvokedItemContainer?.Tag is RailEntry { Destination: { } destination })
            Go(destination);
    }

    private void OnTitleBarBackRequested(TitleBar sender, object args) => GoBack();

    private void InstallBackInputs()
    {
        var back = new KeyboardAccelerator { Key = VirtualKey.Left, Modifiers = VirtualKeyModifiers.Menu };
        back.Invoked += (_, e) =>
        {
            GoBack();
            e.Handled = true;
        };
        RootGrid.KeyboardAccelerators.Add(back);

        var undo = new KeyboardAccelerator { Key = VirtualKey.Z, Modifiers = VirtualKeyModifiers.Control };
        undo.Invoked += (_, e) =>
        {
            if (FocusManager.GetFocusedElement(RootGrid.XamlRoot) is TextBox or PasswordBox) return;
            e.Handled = Session.UndoLast();
        };
        RootGrid.KeyboardAccelerators.Add(undo);
        RootGrid.KeyboardAcceleratorPlacementMode = KeyboardAcceleratorPlacementMode.Hidden;

        RootGrid.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler(OnRootPointerPressed), true);
    }

    private void OnRootPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        CloseSearchOverlayOnPressOutside(e);
        PointerPointProperties props = e.GetCurrentPoint(RootGrid).Properties;
        if (!props.IsXButton1Pressed) return;
        GoBack();
        e.Handled = true;
    }
}
