using System;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Deckle.Core;
using Deckle.Catalog;
using Deckle.Diagnostics;
using Deckle.Shell;
using Deckle.Localization;

namespace Deckle.Audio.Views;

public sealed partial class RecordingPage : Page
{
    public RecordingViewModel ViewModel { get; } = new();

    private bool _initializing;

    public RecordingPage()
    {
        InitializeComponent();
        NavigationCacheMode = NavigationCacheMode.Required;
        VoiceMeter.ViewModel = ViewModel;
        ViewModel.MicrophoneNeeded += (_, _) => VoiceMeter.Stop();
        ComposeVoiceLevelSection();
        ComposePreprocessingSection();
        ComposeExclusiveModeCard();
        LoadAndSync();
    }

    private SettingsComposer? _exclusiveModeComposer;

    private void ComposeExclusiveModeCard()
    {
        _exclusiveModeComposer = new SettingsComposer(ExclusiveModeHost, ViewModel);
        _exclusiveModeComposer.Compose(ViewModel.ExclusiveModeSettings);
        _exclusiveModeComposer.DirtyChanged += OnComposedDirtyChanged;
    }

    private SettingsComposer? _voiceLevelComposer;

    private void ComposeVoiceLevelSection()
    {
        _voiceLevelComposer = new SettingsComposer(VoiceLevelHost, ViewModel);
        _voiceLevelComposer.Compose(ViewModel.VoiceLevelSettings);
        _voiceLevelComposer.DirtyChanged += OnComposedDirtyChanged;
        FrameVoiceLevelCard();
    }

    private void FrameVoiceLevelCard()
    {
        foreach (UIElement child in VoiceLevelHost.Children)
        {
            if (child is not CommunityToolkit.WinUI.Controls.SettingsCard card) continue;
            card.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent);
            card.BorderThickness = new Thickness(0);
            card.Loaded += (_, _) =>
            {
                Thickness padding = card.Padding;
                VoiceMeter.Margin = new Thickness(padding.Left, 0, padding.Right, padding.Bottom);
            };
        }
    }

    private SettingsComposer? _preprocessingComposer;

    private void ComposePreprocessingSection()
    {
        _preprocessingComposer = new SettingsComposer(PreprocessingHost, ViewModel);
        _preprocessingComposer.Compose(ViewModel.PreprocessingSettings);
        _preprocessingComposer.DirtyChanged += OnComposedDirtyChanged;
        MoveChecksIntoPreprocessingFold();
    }

    private void MoveChecksIntoPreprocessingFold()
    {
        CommunityToolkit.WinUI.Controls.SettingsExpander? fold = null;
        foreach (UIElement child in PreprocessingHost.Children)
            if (child is CommunityToolkit.WinUI.Controls.SettingsExpander expander) fold = expander;
        if (fold is null) return;

        while (PreprocessingChecks.Children.Count > 0)
        {
            UIElement card = PreprocessingChecks.Children[0];
            PreprocessingChecks.Children.RemoveAt(0);
            fold.Items.Add(card);
        }
    }

    private void OnComposedDirtyChanged(object? sender, EventArgs e) => GateResetLink();

    private void GateResetLink()
    {
        bool voiceDirty =
            (_voiceLevelComposer?.IsDirty() ?? false) ||
            (_preprocessingComposer?.IsDirty() ?? false);
        VoiceSection.IsResetEnabled = voiceDirty;
        Header.IsResetAllEnabled = voiceDirty
            || (_exclusiveModeComposer?.IsDirty() ?? false);
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        LoadAndSync();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        ViewModel.StopListeningPlayback();
        VoiceMeter.Stop();
        base.OnNavigatedFrom(e);
    }

    private void LoadAndSync()
    {
        _initializing = true;
        ViewModel.Load();
        PopulateAudioInputDevices();
        GateResetLink();
        DispatcherQueue.TryEnqueueObserved(
            operation: "init-flag-clear", caller: "recording-page",
            callback: () => _initializing = false,
            rejectSource: "SETTINGS", rejectWhat: "init flag",
            priority: DispatcherQueuePriority.Low);
    }

    private readonly List<string> _audioInputIds = [];

    private void PopulateAudioInputDevices()
    {
        AudioInputCombo.Items.Clear();
        _audioInputIds.Clear();

        AudioInputCombo.Items.Add(Loc.Get("Settings_AudioInput_SystemDefault"));
        _audioInputIds.Add("");

        IReadOnlyList<Internal.MicrophoneEndpoint> endpoints = Internal.MicrophoneEndpointCatalog.Active();
        for (int i = 0; i < endpoints.Count; i++)
        {
            Internal.MicrophoneEndpoint endpoint = endpoints[i];
            string name = endpoint.Name == Internal.CaptureDeviceIdentity.UnknownName
                ? Loc.Format("Settings_AudioInput_Device_Format", i + 1)
                : endpoint.Name;
            AudioInputCombo.Items.Add(name);
            _audioInputIds.Add(endpoint.Id);
        }

        string saved = ViewModel.AudioInputEndpointId;
        int comboIndex = _audioInputIds.IndexOf(saved);
        if (comboIndex < 0)
        {
            AudioInputCombo.Items.Add(Loc.Get("Settings_AudioInput_Missing"));
            _audioInputIds.Add(saved);
            comboIndex = _audioInputIds.Count - 1;
        }
        AudioInputCombo.SelectedIndex = comboIndex;
    }

    private void AudioInputCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        int index = AudioInputCombo.SelectedIndex;
        if (_initializing || index < 0 || index >= _audioInputIds.Count) return;
        ViewModel.AudioInputEndpointId = _audioInputIds[index];
    }

    private async void MicrophoneProperties_Click(object sender, RoutedEventArgs e)
    {
        string id = ViewModel.AudioInputEndpointId;
        var uri = new Uri(id.Length == 0
            ? "ms-settings:sound-defaultinputproperties"
            : "ms-settings:sound-properties?endpointId=" + Uri.EscapeDataString(id));
        bool launched;
        try
        {
            launched = await Windows.System.Launcher.LaunchUriAsync(uri);
        }
        catch (Exception)
        {
            launched = false;
        }
        if (!launched)
            DeckleAudioSource.Log.MicrophonePropertiesLaunchFailed(id.Length == 0 ? "default" : "device");
    }

    private void ResetVoice_Click(object sender, RoutedEventArgs e)
    {
        _voiceLevelComposer?.ResetAll();
        _preprocessingComposer?.ResetAll();

        DeckleSettingsUxSource.Log.SectionReset();
        DeckleSettingsUxSource.Log.SectionResetDetail("Voice");
    }

    private void ResetAll_Click(object sender, RoutedEventArgs e)
    {
        _voiceLevelComposer?.ResetAll();
        _preprocessingComposer?.ResetAll();
        _exclusiveModeComposer?.ResetAll();

        ViewModel.AudioInputEndpointId = new CaptureSettings().AudioInputEndpointId;
        _initializing = true;
        try
        {
            PopulateAudioInputDevices();
        }
        finally { _initializing = false; }

        DeckleSettingsUxSource.Log.SectionReset();
        DeckleSettingsUxSource.Log.SectionResetDetail("Microphone (all)");
    }
}
