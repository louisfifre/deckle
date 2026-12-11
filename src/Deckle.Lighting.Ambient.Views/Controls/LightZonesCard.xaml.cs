using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.WinUI.Controls;
using Deckle.Lighting;
using Deckle.Shell;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Deckle.Localization;

namespace Deckle.Lighting.Ambient.Views;

public sealed partial class LightZonesCard : UserControl
{
    // Use DropDownButton + MenuFlyout: a ComboBox built in code-behind misses its first click (WinUI popup quirk).
    private static readonly (LightZone Zone, string LabelKey)[] ZoneOptions =
    [
        (LightZone.None,   "AmbientLights_Zone_None"),
        (LightZone.Top,    "AmbientLights_Zone_Top"),
        (LightZone.Bottom, "AmbientLights_Zone_Bottom"),
        (LightZone.Left,   "AmbientLights_Zone_Left"),
        (LightZone.Right,  "AmbientLights_Zone_Right"),
    ];

    private static readonly TimeSpan IdentifyFlashDuration = TimeSpan.FromSeconds(3);

    private sealed record LightRow(string LightId, DropDownButton ZoneButton, Slider BrightnessSlider);

    private readonly List<LightRow> _rows = new();
    private LightPlacement? _placement;
    private string? _resolvedGroupId;
    private CancellationTokenSource? _resolveCts;
    private bool _syncingRows;

    public LightZonesCard()
    {
        InitializeComponent();
        Loaded   += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        AmbientSettingsService.Instance.Changed  += OnSettingsChanged;
        HuePairingService.Instance.BridgeChanged += OnBridgeChanged;
        Refresh();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        AmbientSettingsService.Instance.Changed  -= OnSettingsChanged;
        HuePairingService.Instance.BridgeChanged -= OnBridgeChanged;
        CancelResolve();
        _resolvedGroupId = null;
    }

    private void OnSettingsChanged()
        => DispatcherQueue.TryEnqueueObserved(
            operation: "settings-reload", caller: "ambient-light-zones-card",
            callback: Refresh,
            rejectSource: "AMBIENT", rejectWhat: "light zones refresh");

    private void OnBridgeChanged()
        => DispatcherQueue.TryEnqueueObserved(
            operation: "ui-update", caller: "ambient-light-zones-card",
            callback: () =>
            {
                _resolvedGroupId = null;
                Refresh();
            },
            rejectSource: "AMBIENT", rejectWhat: "light zones bridge sync");

    private void Refresh()
    {
        var settings = AmbientSettingsService.Instance.Current;
        string? groupId = settings.HueLastGroupId;
        var bridge = HuePairingService.Instance.Bridge;

        bool show = !string.IsNullOrEmpty(groupId)
                 && bridge is { IsPaired: true };
        Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        if (!show) return;

        if (!string.Equals(groupId, _resolvedGroupId, StringComparison.Ordinal))
        {
            _ = ResolveAsync(bridge!, groupId!);
            return;
        }

        SyncRows();
    }

    private async Task ResolveAsync(HueBridgeClient bridge, string groupId)
    {
        CancelResolve();
        var cts = new CancellationTokenSource();
        _resolveCts = cts;
        _resolvedGroupId = groupId;

        ClearRows();
        ResolvingRing.IsActive = true;
        try
        {
            var placement = await LightPlacementResolver
                .ResolveAsync(bridge, groupId, cts.Token)
                .ConfigureAwait(true);
            if (cts.IsCancellationRequested) return;

            _placement = placement;
            BuildRows();
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            if (ReferenceEquals(_resolveCts, cts)) ResolvingRing.IsActive = false;
        }
    }

    private void CancelResolve()
    {
        try { _resolveCts?.Cancel(); } catch { }
        _resolveCts?.Dispose();
        _resolveCts = null;
    }

    private void ClearRows()
    {
        _placement = null;
        _rows.Clear();
        LightsExpander.Items.Clear();
        EmptyStateText.Visibility = Visibility.Collapsed;
    }

    private void BuildRows()
    {
        _rows.Clear();
        LightsExpander.Items.Clear();

        var lights = _placement?.Lights ?? [];
        EmptyStateText.Visibility = lights.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (lights.Count == 0) return;

        var settings = AmbientSettingsService.Instance.Current;

        _syncingRows = true;
        try
        {
            foreach (var light in lights)
            {
                var zone = ZoneOf(settings, light.Id);
                LightsExpander.Items.Add(BuildRow(light, zone, settings));
            }
        }
        finally
        {
            _syncingRows = false;
        }
    }

    private SettingsCard BuildRow(LightDescriptor light, LightZone zone, AmbientSettings settings)
    {
        var zoneButton = new DropDownButton
        {
            Content  = LabelFor(zone),
            MinWidth = 120,
            HorizontalContentAlignment = HorizontalAlignment.Left,
        };
        AutomationProperties.SetName(zoneButton, Loc.Format("AmbientLights_ZoneName_Format", light.Name));
        var flyout = new MenuFlyout();
        foreach (var option in ZoneOptions)
        {
            var item = new MenuFlyoutItem { Text = Loc.Get(option.LabelKey) };
            var target = option.Zone;
            item.Click += (_, _) => OnZonePicked(light.Id, target);
            flyout.Items.Add(item);
        }
        zoneButton.Flyout = flyout;

        var slider = new Slider
        {
            Minimum       = 0,
            Maximum       = 100,
            StepFrequency = 1,
            SmallChange   = 1,
            LargeChange   = 10,
            Width         = 160,
            VerticalAlignment = VerticalAlignment.Center,
            Value         = BrightnessPercentOf(settings, light.Id),
        };
        string brightnessName = Loc.Format("AmbientLights_BrightnessName_Format", light.Name);
        AutomationProperties.SetName(slider, brightnessName);
        ToolTipService.SetToolTip(slider, brightnessName);
        slider.ValueChanged += (_, args) => OnBrightnessChanged(light.Id, args.NewValue);

        var identifyButton = new Button
        {
            Content   = Loc.Get("AmbientLights_Identify"),
            IsEnabled = light.IsReachable,
        };
        AutomationProperties.SetName(identifyButton, Loc.Format("AmbientLights_IdentifyName_Format", light.Name));
        identifyButton.Click += (_, _) => _ = IdentifyAsync(identifyButton, light.Id);

        _rows.Add(new LightRow(light.Id, zoneButton, slider));

        var card = new SettingsCard
        {
            Header      = light.Name,
            Content     = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing     = 8,
                Children    = { slider, zoneButton, identifyButton },
            },
        };
        if (!light.IsReachable) card.Description = Loc.Get("AmbientLights_Offline");
        return card;
    }

    private void SyncRows()
    {
        var settings = AmbientSettingsService.Instance.Current;
        _syncingRows = true;
        try
        {
            foreach (var row in _rows)
            {
                row.ZoneButton.Content = LabelFor(ZoneOf(settings, row.LightId));

                double percent = BrightnessPercentOf(settings, row.LightId);
                if (Math.Abs(row.BrightnessSlider.Value - percent) > 0.5)
                    row.BrightnessSlider.Value = percent;
            }
        }
        finally
        {
            _syncingRows = false;
        }
    }

    private LightZone ZoneOf(AmbientSettings settings, string lightId)
        => LightZoneAssignment.Resolve(lightId, settings.LightZones, _placement?.SuggestedZones);

    private static void WriteZone(AmbientSettings settings, string lightId, LightZone zone)
    {
        settings.LightZones = new Dictionary<string, LightZone>(settings.LightZones)
        {
            [lightId] = zone,
        };
    }

    private void OnZonePicked(string lightId, LightZone zone)
    {
        WriteZone(AmbientSettingsService.Instance.Current, lightId, zone);
        AmbientSettingsService.Instance.Save();

        DeckleAmbientSource.Log.LightZoneUpdated();
        DeckleAmbientSource.Log.LightZoneUpdatedDetail(lightId, zone.ToString());

        foreach (var row in _rows)
            if (row.LightId == lightId) row.ZoneButton.Content = LabelFor(zone);
    }

    private void OnBrightnessChanged(string lightId, double percent)
    {
        if (_syncingRows) return;

        double value = Math.Clamp(percent / 100.0, 0.0, 1.0);
        var settings = AmbientSettingsService.Instance.Current;
        settings.LightBrightness = new Dictionary<string, double>(settings.LightBrightness)
        {
            [lightId] = value,
        };
        AmbientSettingsService.Instance.Save();
        DeckleAmbientSource.Log.LightBrightnessChanged(lightId, value);
    }

    private async Task IdentifyAsync(Button button, string lightId)
    {
        if (_placement?.Bridge is not { } bridge) return;

        var originalContent = button.Content;
        button.IsEnabled = false;
        button.Content   = Loc.Get("AmbientLights_Identifying");
        try
        {
            await bridge.IdentifyLightAsync(lightId).ConfigureAwait(true);
            await Task.Delay(IdentifyFlashDuration).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            LightPlacementResolver.LogCallFailed("identify", ex);
        }
        finally
        {
            try { await bridge.StopIdentifyAsync(lightId).ConfigureAwait(true); }
            catch { }

            button.Content   = originalContent;
            button.IsEnabled = true;
        }
    }

    private static double BrightnessPercentOf(AmbientSettings settings, string lightId)
        => settings.LightBrightness.TryGetValue(lightId, out var b)
            ? Math.Clamp(b, 0.0, 1.0) * 100.0
            : 100.0;

    private static string LabelFor(LightZone zone)
    {
        foreach (var option in ZoneOptions)
            if (option.Zone == zone) return Loc.Get(option.LabelKey);
        return Loc.Get(ZoneOptions[0].LabelKey);
    }
}
