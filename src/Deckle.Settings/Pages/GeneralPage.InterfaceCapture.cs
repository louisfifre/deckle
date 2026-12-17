using System.ComponentModel;
using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Deckle.Catalog;
using Deckle.Diagnostics;
using Deckle.Localization;

namespace Deckle.Settings;

public sealed partial class GeneralPage
{
    private string? _lastCaptureFolder;

    private void WireInterfaceCapture()
    {
        ViewModel.PropertyChanged += OnViewModelPropertyChangedForCapture;
        RefreshCaptureCard();
    }

    private void OnViewModelPropertyChangedForCapture(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(GeneralViewModel.DeveloperMode))
            RefreshCaptureCard();
    }

    private void RefreshCaptureCard()
    {
        bool available = ViewModel.DeveloperMode && SettingsHost.CaptureInterface is not null;
        CaptureInterfaceCard.Visibility = available ? Visibility.Visible : Visibility.Collapsed;
        if (!available) CaptureInterfaceInfoBar.IsOpen = false;
    }

    private async void CaptureInterfaceButton_Click(object sender, RoutedEventArgs e)
    {
        if (SettingsHost.CaptureInterface is not { } capture) return;

        CaptureInterfaceInfoBar.IsOpen = false;
        CaptureInterfaceButton.IsEnabled = false;
        CaptureInterfaceRing.Visibility = Visibility.Visible;
        CaptureInterfaceRing.IsActive = true;
        try
        {
            InterfaceCaptureOutcome? outcome = await capture();
            if (outcome is not null) ShowCaptureOutcome(outcome);
        }
        catch (Exception)
        {
            _lastCaptureFolder = null;
            ShowCaptureMessage(InfoBarSeverity.Error, Text("GeneralCaptureInterface_Failed"));
        }
        finally
        {
            CaptureInterfaceRing.IsActive = false;
            CaptureInterfaceRing.Visibility = Visibility.Collapsed;
            CaptureInterfaceButton.IsEnabled = true;
        }
    }

    private void ShowCaptureOutcome(InterfaceCaptureOutcome outcome)
    {
        _lastCaptureFolder = outcome.Captured > 0 ? outcome.Folder : null;

        if (outcome.Captured == 0)
            ShowCaptureMessage(InfoBarSeverity.Error, Text("GeneralCaptureInterface_Failed"));
        else if (outcome.Failed > 0)
            ShowCaptureMessage(InfoBarSeverity.Warning,
                Text("GeneralCaptureInterface_Partial_Format", outcome.Captured, outcome.Failed));
        else
            ShowCaptureMessage(InfoBarSeverity.Success,
                Text("GeneralCaptureInterface_Done_Format", outcome.Captured));
    }

    private static string Text(string key, params object[] args)
        => string.Format(System.Globalization.CultureInfo.CurrentCulture,
            Loc.GetFrom("Deckle.Settings", key), args);

    private void ShowCaptureMessage(InfoBarSeverity severity, string message)
    {
        CaptureInterfaceInfoBar.Severity = severity;
        CaptureInterfaceInfoBar.Message = message;
        OpenCaptureFolderButton.Visibility = _lastCaptureFolder is null ? Visibility.Collapsed : Visibility.Visible;
        CaptureInterfaceInfoBar.IsOpen = true;
    }

    private void OpenCaptureFolderButton_Click(object sender, RoutedEventArgs e)
    {
        if (_lastCaptureFolder is null) return;
        try
        {
            Process.Start(new ProcessStartInfo { FileName = _lastCaptureFolder, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            DeckleSettingsUxSource.Log.FolderActionFailed("open", ExceptionTypeName.Of(ex), ex.HResult, ex.Message);
        }
    }
}
