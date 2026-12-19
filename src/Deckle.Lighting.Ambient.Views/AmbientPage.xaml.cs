using System;
using System.Collections.Generic;
using System.ComponentModel;
using Deckle.Catalog;
using Deckle.Diagnostics;
using Deckle.Shell;
using Deckle.Vision;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Deckle.Localization;

namespace Deckle.Lighting.Ambient.Views;

public sealed partial class AmbientPage : Page
{
    public AmbientViewModel ViewModel { get; } = new();

    private readonly List<SettingsComposer> _composers = new();

    private bool _loading = true;

    public AmbientPage()
    {
        InitializeComponent();

        Header.ResetDetail = Loc.Get("Settings_ResetAmbientDialog_Detail");

        string previewLink = Loc.GetFrom("Deckle.Lighting.Ambient.Views", "AmbientPreviewLink");
        BehaviourSection.LinkText = previewLink;
        TuningSection.LinkText = previewLink;

        ViewModel.Load();
        ComposeRegion(StateHost, ViewModel.StateSettings);
        ComposeRegion(BehaviourHost, ViewModel.BehaviourSettings);
        ComposeRegion(TuningHost, ViewModel.TuningSettings);

        ViewModel.PropertyChanged += OnViewModelPropertyChanged;
        Header.IsResetAllEnabled = ViewModel.CanReset;

        _paneWidth    = PreviewColumn.Width;
        _paneMinWidth = PreviewColumn.MinWidth;
        SyncPreviewPane();
        WireSplitterReveal();

        Loaded   += AmbientPage_Loaded;
        Unloaded += AmbientPage_Unloaded;
    }

    private GridLength _paneWidth;
    private double _paneMinWidth;
    private bool _paneOpen;

    private void OpenPreview_Click(object sender, RoutedEventArgs e)
    {
        _paneOpen = true;
        SyncPreviewPane();
    }

    private void Preview_CloseRequested(object sender, RoutedEventArgs e)
    {
        _paneOpen = false;
        SyncPreviewPane();
    }

    private void SyncPreviewPane()
    {
        if (_paneOpen)
        {
            PreviewColumn.MinWidth = _paneMinWidth;
            PreviewColumn.Width    = _paneWidth;
        }
        else
        {
            if (PreviewColumn.Width.IsAbsolute && PreviewColumn.Width.Value > 0)
                _paneWidth = PreviewColumn.Width;
            PreviewColumn.MinWidth = 0;
            PreviewColumn.Width    = new GridLength(0);
        }

        var visibility = _paneOpen ? Visibility.Visible : Visibility.Collapsed;
        PreviewSplitter.Visibility = visibility;
        PreviewPane.Visibility     = visibility;

        Preview.IsActive = _paneOpen;
    }

    private void WireSplitterReveal()
    {
        bool over = false, pressed = false, focused = false;
        void Update() => PreviewSplitter.IsThumbVisible = over || pressed || focused;

        PreviewSplitter.PointerEntered += (_, _) => { over = true;  Update(); };
        PreviewSplitter.PointerExited  += (_, _) => { over = false; Update(); };
        PreviewSplitter.AddHandler(PointerPressedEvent,
            new PointerEventHandler((_, _) => { pressed = true;  Update(); }), handledEventsToo: true);
        PreviewSplitter.AddHandler(PointerReleasedEvent,
            new PointerEventHandler((_, _) => { pressed = false; Update(); }), handledEventsToo: true);
        PreviewSplitter.AddHandler(PointerCaptureLostEvent,
            new PointerEventHandler((_, _) => { pressed = false; Update(); }), handledEventsToo: true);
        PreviewSplitter.GotFocus  += (_, _) => { focused = PreviewSplitter.FocusState == FocusState.Keyboard; Update(); };
        PreviewSplitter.LostFocus += (_, _) => { focused = false; Update(); };
    }

    private void ComposeRegion(Panel host, IReadOnlyList<SettingDescriptor> settings)
    {
        var composer = new SettingsComposer(host, ViewModel);
        composer.Compose(settings);
        _composers.Add(composer);
    }

    private void AmbientPage_Loaded(object sender, RoutedEventArgs e)
    {
        ViewModel.Load();
        ResyncFromSettings();
        RebuildProfiles();
        SyncHueBridgeUi();
        _ = LoadStoredHueGroupAsync();

        AmbientSettingsService.Instance.Changed += OnSettingsChanged;
        HuePairingService.Instance.BridgeChanged += OnHueBridgeChanged;
        _engine = AmbientEngine.Current;
        if (_engine is not null) _engine.StateChanged += OnEngineStateChanged;

        _loading = false;
    }

    private void AmbientPage_Unloaded(object sender, RoutedEventArgs e)
    {
        try { _huePairCts?.Cancel(); } catch { }
        _huePairCts?.Dispose();
        _huePairCts = null;

        AmbientSettingsService.Instance.Changed -= OnSettingsChanged;
        HuePairingService.Instance.BridgeChanged -= OnHueBridgeChanged;
        if (_engine is not null) _engine.StateChanged -= OnEngineStateChanged;
        _engine = null;
        _loading = true;
    }

    private AmbientEngine? _engine;

    private void OnEngineStateChanged(AmbientEngineState state)
    {
        string? message = state == AmbientEngineState.Error
            ? StartFailedMessage(_engine?.LastStartFailure ?? AmbientStartFailure.Other)
            : null;
        DispatcherQueue.TryEnqueueObserved(
            operation: "ui-update", caller: "ambient-page-start-failed",
            callback: () =>
            {
                if (state == AmbientEngineState.Error)
                {
                    StartFailedInfoBar.Message = message ?? string.Empty;
                    StartFailedInfoBar.IsOpen = true;
                }
                else if (state is AmbientEngineState.Starting or AmbientEngineState.Running)
                {
                    StartFailedInfoBar.IsOpen = false;
                }
            },
            rejectSource: "AMBIENT", rejectWhat: "start failed banner");
    }

    private static string? StartFailedMessage(AmbientStartFailure failure) => failure switch
    {
        AmbientStartFailure.NoEntertainmentArea => Loc.Get("AmbientStartFailed_NoArea"),
        AmbientStartFailure.NoClientKey         => Loc.Get("AmbientStartFailed_NoClientKey"),
        _                                       => null,
    };

    private void ResyncFromSettings()
    {
        bool prevLoading = _loading;
        _loading = true;
        try
        {
            var s = AmbientSettingsService.Instance.Current;

            PopulateMonitorChoices(s.SelectedMonitorDeviceName);

            if (!s.Enabled) StartFailedInfoBar.IsOpen = false;
            bool paired = !string.IsNullOrEmpty(s.HueBridgeIp)
                       && !string.IsNullOrEmpty(s.HueBridgeId)
                       && !string.IsNullOrEmpty(s.HueUsername)
                       && !string.IsNullOrEmpty(s.HueLastGroupId);
            NotPairedInfoBar.IsOpen = !paired;
        }
        finally
        {
            _loading = prevLoading;
        }
    }

    private void OnSettingsChanged()
    {
        DispatcherQueue.TryEnqueueObserved(
            operation: "settings-reload", caller: "ambient-page",
            callback: () =>
            {
                ViewModel.Load();
                ResyncFromSettings();
                SyncProfiles();
            },
            rejectSource: "AMBIENT", rejectWhat: "settings reload");
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AmbientViewModel.CanReset))
            Header.IsResetAllEnabled = ViewModel.CanReset;
        else
            SyncSelectedProfile();
    }

    private void ResetAll_Click(object sender, RoutedEventArgs e)
    {
        DeckleSettingsUxSource.Log.SectionReset();
        DeckleSettingsUxSource.Log.SectionResetDetail("Ambient page");
        ViewModel.ResetDefaults();
    }

    private void PopulateMonitorChoices(string? selectedDeviceName)
    {
        MonitorCombo.Items.Clear();
        MonitorCombo.Items.Add(new ComboBoxItem
        {
            Content = Loc.Get("AmbientMonitor_Primary"),
            Tag = null,
        });

        ComboBoxItem? selected = null;
        var monitors = ScreenCaptureService.GetAvailableMonitors();
        for (var index = 0; index < monitors.Count; index++)
        {
            var monitor = monitors[index];
            var primarySuffix = monitor.IsPrimary
                ? Loc.Get("AmbientMonitor_CurrentPrimarySuffix")
                : string.Empty;
            var item = new ComboBoxItem
            {
                Content = Loc.Format(
                    "AmbientMonitor_DisplayFormat",
                    index + 1,
                    monitor.Width,
                    monitor.Height,
                    primarySuffix),
                Tag = monitor.DeviceName,
            };
            MonitorCombo.Items.Add(item);

            if (string.Equals(
                selectedDeviceName,
                monitor.DeviceName,
                StringComparison.Ordinal))
            {
                selected = item;
            }
        }

        if (selected is null && !string.IsNullOrEmpty(selectedDeviceName))
        {
            selected = new ComboBoxItem
            {
                Content = Loc.Format("AmbientMonitor_UnavailableFormat", selectedDeviceName),
                Tag = selectedDeviceName,
            };
            MonitorCombo.Items.Add(selected);
        }

        MonitorCombo.SelectedItem = selected ?? MonitorCombo.Items[0];
    }

    private void MonitorCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || MonitorCombo.SelectedItem is not ComboBoxItem item) return;

        AmbientSettingsService.Instance.Current.SelectedMonitorDeviceName = item.Tag as string;
        AmbientSettingsService.Instance.Save();
    }

    private void ConfigureBridgeButton_Click(object sender, RoutedEventArgs e)
    {
        HueBridgeExpander.IsExpanded = true;
        HueBridgeExpander.StartBringIntoView();
    }
}
