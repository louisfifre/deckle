using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Deckle.Catalog;
using Deckle.Diagnostics;
using Deckle.Lighting;
using Deckle.Shell;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Deckle.Localization;

namespace Deckle.Lighting.Ambient.Views;

public sealed partial class AmbientPage
{
    private CancellationTokenSource? _huePairCts;
    private bool _hueIsPairing;
    private HueBridge? _hueDiscoveredBridge;
    private IReadOnlyList<HueGroup> _hueGroups = [];
    private bool _hueGroupComboSuppress;

    private void OnHueBridgeChanged()
    {
        if (DispatcherQueue.HasThreadAccess) SyncHueBridgeUi();
        else                                 DispatcherQueue.TryEnqueueObserved(
            operation: "ui-update", caller: "ambient-page-hue",
            callback: SyncHueBridgeUi,
            rejectSource: "AMBIENT", rejectWhat: "hue bridge sync");
    }

    private void SyncHueBridgeUi()
    {
        var paired = HuePairingService.Instance.PairedBridge;
        var bridge = HuePairingService.Instance.Bridge;

        if (paired is null || bridge is null || !bridge.IsPaired)
        {
            HueBridgeStatusDot.Fill   = GetThemeBrush("SystemFillColorNeutralBrush");
            HueBridgeStatusText.Text  = Loc.Get("AmbientHue_Status_NotPaired");
            HuePairLabel.Text         = Loc.Get("AmbientHue_PairLabel_Pair");

            HueGroupCard.Visibility  = Visibility.Collapsed;
            HueForgetCard.Visibility = Visibility.Collapsed;

            _hueGroupComboSuppress = true;
            HueGroupComboBox.Items.Clear();
            HueGroupComboBox.IsEnabled = false;
            _hueGroupComboSuppress = false;
            return;
        }

        HueBridgeStatusDot.Fill   = GetThemeBrush("SystemFillColorSuccessBrush");
        HueBridgeStatusText.Text  = Loc.Get("AmbientHue_Status_Paired");
        HueBridgeIpTextBox.Text   = paired.InternalIpAddress;
        HuePairLabel.Text         = Loc.Get("AmbientHue_PairLabel_Repair");
        HueGroupCard.Visibility  = Visibility.Visible;
        HueForgetCard.Visibility = Visibility.Visible;
        HueListGroupsButton.IsEnabled = true;
    }

    private static Brush GetThemeBrush(string resourceKey)
        => (Brush)Application.Current.Resources[resourceKey];

    private void SetHuePairStatus(string text)
    {
        HuePairStatusText.Text = text;
        HuePairStatusText.Visibility = string.IsNullOrEmpty(text)
            ? Visibility.Collapsed
            : Visibility.Visible;
    }

    private async void OnHueDiscoverClick(object sender, RoutedEventArgs e)
        => await DiscoverHueAsync(useCloud: false);

    private async void OnHueCloudDiscoverClick(object sender, RoutedEventArgs e)
        => await DiscoverHueAsync(useCloud: true);

    private async Task DiscoverHueAsync(bool useCloud)
    {
        Control activeButton = useCloud ? HueCloudDiscoverButton : HueDiscoverButton;
        activeButton.IsEnabled = false;
        if (!useCloud)
            HueCloudDiscoverButton.Visibility = Visibility.Collapsed;
        SetHuePairStatus(string.Empty);
        try
        {
            IReadOnlyList<HueBridge> bridges = useCloud
                ? await HuePairingService.Instance.DiscoverViaCloudAsync().ConfigureAwait(true)
                : await HuePairingService.Instance.DiscoverAsync().ConfigureAwait(true);
            if (bridges.Count > 0)
            {
                _hueDiscoveredBridge = bridges[0];
                HueBridgeIpTextBox.Text = _hueDiscoveredBridge.InternalIpAddress;
                if (useCloud)
                    HueCloudDiscoverButton.Visibility = Visibility.Collapsed;
            }
            else
            {
                SetHuePairStatus(Loc.Get(useCloud
                    ? "AmbientHue_Discovery_OnlineEmpty"
                    : "AmbientHue_Discovery_LocalEmpty"));
                if (!useCloud)
                    HueCloudDiscoverButton.Visibility = Visibility.Visible;
            }
        }
        catch (Exception ex)
        {
            if (useCloud)
            {
                DeckleLightingSource.Log.DiscoveryFailed(ExceptionTypeName.Of(ex), ex.Message);
            }
            else
            {
                DeckleLightingSource.Log.LocalDiscoveryFailed(
                    ExceptionTypeName.Of(ex),
                    ex.Message,
                    (ex as System.ComponentModel.Win32Exception)?.NativeErrorCode ?? 0);
            }
            SetHuePairStatus(Loc.Get("AmbientHue_Discovery_Failed"));
        }
        finally
        {
            activeButton.IsEnabled = true;
        }
    }

    private async void OnHuePairClick(object sender, RoutedEventArgs e)
    {
        if (_hueIsPairing) return;

        var ip = HueBridgeIpTextBox.Text?.Trim();
        if (string.IsNullOrEmpty(ip))
        {
            SetHuePairStatus(Loc.Get("AmbientHue_PairStatus_IpRequired"));
            return;
        }

        if (HuePairingService.Instance.IsPaired)
        {
            bool confirmed = await ConfirmationService.RequestAsync(
                this.XamlRoot,
                new ConfirmationRequest(
                    Loc.Get("AmbientHue_RepairDialog_Title"),
                    Loc.Get("AmbientHue_RepairDialog_Content"),
                    Loc.Get("Common_Replace"),
                    IsDestructive: true));
            if (!confirmed) return;
        }

        try { _huePairCts?.Cancel(); } catch { }
        _huePairCts?.Dispose();
        _huePairCts = new CancellationTokenSource();
        _hueIsPairing = true;

        HuePairButton.IsEnabled = false;
        HuePairLabel.Text       = Loc.Get("AmbientHue_PairLabel_Waiting");
        SetHuePairStatus(Loc.Get("AmbientHue_PairStatus_PressLink"));

        var target = _hueDiscoveredBridge is { } discovered
                     && string.Equals(discovered.InternalIpAddress, ip, StringComparison.Ordinal)
            ? discovered
            : new HueBridge(Id: "manual", InternalIpAddress: ip, Port: 443);
        try
        {
            await HuePairingService.Instance
                .PairAsync(target, ct: _huePairCts.Token)
                .ConfigureAwait(true);
            await ListHueGroupsAsync().ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            SetHuePairStatus(Loc.Get("AmbientHue_PairStatus_Cancelled"));
        }
        catch (TimeoutException)
        {
            SetHuePairStatus(Loc.Get("AmbientHue_PairStatus_TimedOut"));
        }
        catch (Exception ex)
        {
            SetHuePairStatus(Loc.Format("AmbientHue_PairStatus_Failed_Format", ex.Message));
            DeckleAmbientSource.Log.AmbientPagePairFailed(ExceptionTypeName.Of(ex), ex.Message);
        }
        finally
        {
            _hueIsPairing = false;
            HuePairButton.IsEnabled = true;
        }
    }

    private async void OnHueListGroupsClick(object sender, RoutedEventArgs e)
        => await ListHueGroupsAsync().ConfigureAwait(true);

    private async Task ListHueGroupsAsync()
    {
        if (!HuePairingService.Instance.IsPaired) return;

        HueListGroupsButton.IsEnabled = false;
        SetHuePairStatus(string.Empty);
        try
        {
            await LoadHueGroupsAsync().ConfigureAwait(true);
        }
        catch (HueBridgeUnreachableException ex)
        {
            DeckleAmbientSource.Log.AmbientPageListGroupsFailed(ExceptionTypeName.Of(ex), ex.Message);
            await RelocateHueBridgeAsync(ex).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            DeckleAmbientSource.Log.AmbientPageListGroupsFailed(ExceptionTypeName.Of(ex), ex.Message);
            SetHuePairStatus(Loc.Get("AmbientHue_ListGroups_Failed"));
        }
        finally
        {
            HueListGroupsButton.IsEnabled = true;
        }
    }

    private async Task RelocateHueBridgeAsync(HueBridgeUnreachableException cause)
    {
        string silentAddress = HuePairingService.Instance.PairedBridge?.InternalIpAddress ?? "";
        SetHuePairStatus(Loc.Format("AmbientHue_ListGroups_Searching_Format", silentAddress));

        HueBridgeClient relocated;
        try
        {
            relocated = await HuePairingService.Instance
                .RelocateBridgeAsync(cause)
                .ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            DeckleAmbientSource.Log.AmbientPageListGroupsFailed(ExceptionTypeName.Of(ex), ex.Message);
            SetHuePairStatus(Loc.Format("AmbientHue_ListGroups_NotFound_Format", silentAddress));
            return;
        }

        try
        {
            await LoadHueGroupsAsync().ConfigureAwait(true);
            SetHuePairStatus(Loc.Format(
                "AmbientHue_ListGroups_Relocated_Format", relocated.Bridge.InternalIpAddress));
        }
        catch (Exception ex)
        {
            DeckleAmbientSource.Log.AmbientPageListGroupsFailed(ExceptionTypeName.Of(ex), ex.Message);
            SetHuePairStatus(Loc.Get("AmbientHue_ListGroups_Failed"));
        }
    }

    private async Task LoadHueGroupsAsync()
    {
        _hueGroups = HueGroupSelection.EntertainmentAreas(await HuePairingService.Instance
            .ListGroupsAsync()
            .ConfigureAwait(true));

        _hueGroupComboSuppress = true;
        HueGroupComboBox.Items.Clear();
        foreach (var g in _hueGroups)
        {
            HueGroupComboBox.Items.Add(new ComboBoxItem
            {
                Content = g.DisplayLabel,
                Tag     = g,
            });
        }

        HueGroupComboBox.IsEnabled = _hueGroups.Count > 0;
        if (_hueGroups.Count > 0)
        {
            int preselect = HueGroupSelection.IndexOf(
                _hueGroups.Select(g => g.Id).ToArray(),
                AmbientSettingsService.Instance.Current.HueLastGroupId);
            HueGroupComboBox.SelectedIndex = preselect;
            if (preselect < 0 && !string.IsNullOrEmpty(AmbientSettingsService.Instance.Current.HueLastGroupId))
                SetHuePairStatus(Loc.Get("AmbientHue_ListGroups_StoredGone"));
        }
        else
        {
            SetHuePairStatus(Loc.Get("AmbientHue_ListGroups_NoArea"));
        }
        _hueGroupComboSuppress = false;
    }

    private async Task LoadStoredHueGroupAsync()
    {
        if (HueGroupComboBox.Items.Count > 0 || !HuePairingService.Instance.IsPaired) return;
        if (string.IsNullOrEmpty(AmbientSettingsService.Instance.Current.HueLastGroupId)) return;

        try
        {
            await LoadHueGroupsAsync().ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            DeckleAmbientSource.Log.AmbientPageListGroupsFailed(ExceptionTypeName.Of(ex), ex.Message);
            SetHuePairStatus(Loc.Get("AmbientHue_ListGroups_Failed"));
        }
    }

    private void OnHueGroupSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_hueGroupComboSuppress) return;
        if (HueGroupComboBox.SelectedItem is not ComboBoxItem { Tag: HueGroup group }) return;

        AmbientSettingsService.Instance.Current.HueLastGroupId = group.Id;
        AmbientSettingsService.Instance.Save();
    }

    private async void OnHueForgetClick(object sender, RoutedEventArgs e)
    {
        bool confirmed = await ConfirmationService.RequestAsync(
            this.XamlRoot,
            new ConfirmationRequest(
                Loc.Get("AmbientHue_ForgetDialog_Title"),
                Loc.Get("AmbientHue_ForgetDialog_Content"),
                Loc.Get("AmbientHue_ForgetDialog_PrimaryButton"),
                IsDestructive: true));
        if (!confirmed) return;

        HuePairingService.Instance.Forget();
        SetHuePairStatus("");
        HueBridgeIpTextBox.Text = "";
    }
}
