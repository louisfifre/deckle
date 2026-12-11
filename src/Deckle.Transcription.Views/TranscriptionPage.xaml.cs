using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using Deckle.Catalog;
using Deckle.Settings;
using Deckle.Transcription;
using Deckle.Diagnostics;
using Deckle.Localization;

namespace Deckle.Transcription.Views;

public sealed partial class TranscriptionPage : Page
{
    public TranscriptionViewModel ViewModel { get; } = new();

    private bool _initializing;

    private bool _startupUseGpu;
    private string _startupParakeetFolder = "";
    private ParakeetEncoderPrecision _startupParakeetEncoder;

    public TranscriptionPage()
    {
        DeckleWhispSource.Log.PageInitStart();
        try
        {
            InitializeComponent();
            DeckleWhispSource.Log.PageInitComplete();
        }
        catch (Exception ex)
        {
            DeckleWhispSource.Log.PageInitFailed(ex.GetType().Name, ex.Message);
            DeckleWhispSource.Log.PageStackTrace(ex.StackTrace ?? "(no stack)");
            throw;
        }

        Header.ResetDetail = Loc.Get("Settings_ResetTranscriptionDialog_Detail");

        IsTabStop = true;

        NavigationCacheMode = NavigationCacheMode.Required;

        ComposeSettings();

        Loaded += (_, _) =>
        {
            DeckleWhispSource.Log.PageLoadedStart();
            try
            {
                ViewModel.PropertyChanged -= OnViewModelPropertyChanged;
                ViewModel.PropertyChanged += OnViewModelPropertyChanged;

                DeckleWhispSource.Log.PageReady();
                DeckleWhispSource.Log.PageLoadedComplete();
            }
            catch (Exception ex)
            {
                DeckleWhispSource.Log.PageLoadedFailed(ex.GetType().Name, ex.Message);
                DeckleWhispSource.Log.PageStackTrace(ex.StackTrace ?? "(no stack)");
            }
        };
    }

    private readonly List<SettingsComposer> _composers = new();
    private readonly List<SettingsComposer> _segmentationComposers = new();
    private SettingsComposer? _switchComposer;
    private SettingsComposer? _overlayComposer;
    private SettingsComposer? _recordingLimitComposer;
    private bool _segmentationShown;

    private void ComposeSettings()
    {
        _switchComposer = new SettingsComposer(StreamingSwitchHost, ViewModel);
        _switchComposer.Compose(ViewModel.StreamingSwitch);

        _overlayComposer = ComposeRegion(BehaviourHost, ViewModel.BehaviourSettings);
        _recordingLimitComposer = ComposeRegion(RecordingLimitHost, ViewModel.RecordingLimitSettings);

        ComposeRegion(SpeechEngineHost, ViewModel.SpeechEngineSettings);
        ComposeRegion(ModelsDirectoryHost, ViewModel.ModelsDirectorySettingsManifest);
        ComposeRegion(UseGpuHost, ViewModel.UseGpuSettingsManifest);

        ComposeRegion(SegmentationHost, ViewModel.SegmentationSettings, _segmentationComposers);
        ComposeRegion(SilenceGuardsHost, ViewModel.SilenceGuardSettings, _segmentationComposers);
    }

    private SettingsComposer ComposeRegion(
        Panel host,
        IReadOnlyList<SettingDescriptor> settings,
        List<SettingsComposer>? into = null)
    {
        var composer = new SettingsComposer(host, ViewModel);
        composer.DirtyChanged += (_, _) => GateResetAll();
        composer.Compose(settings);
        (into ?? _composers).Add(composer);
        return composer;
    }

    private IEnumerable<SettingsComposer> ResettableComposers() =>
        _segmentationShown ? _composers.Concat(_segmentationComposers) : _composers;

    private void GateResetAll()
    {
        Header.IsResetAllEnabled = ResettableComposers().Any(c => c.IsDirty());
        WhileYouSpeakSection.IsResetEnabled =
            (_overlayComposer?.IsDirty() ?? false) || (_recordingLimitComposer?.IsDirty() ?? false);
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _initializing = true;
        ViewModel.Load();
        _startupUseGpu = ViewModel.UseGpu;
        _startupParakeetFolder = ViewModel.ParakeetModelDirectory;
        _startupParakeetEncoder = ViewModel.ParakeetEncoder;
        _initializing = false;
        UpdateRestartState();

        _segmentationShown = SettingsService.Instance.Current.Developer.DeveloperMode;
        SegmentationSection.Visibility = _segmentationShown ? Visibility.Visible : Visibility.Collapsed;
        GateResetAll();

        bool speechReady = SettingsHost.IsSpeechProvisioned?.Invoke() ?? true;
        SetupInfoBar.IsOpen = !speechReady;
    }

    private void OnSetupClick(object sender, RoutedEventArgs e) =>
        SettingsHost.OpenSetupWizard?.Invoke();

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_initializing) return;
        switch (e.PropertyName)
        {
            case nameof(TranscriptionViewModel.UseGpu):
            case nameof(TranscriptionViewModel.ParakeetModelDirectory):
            case nameof(TranscriptionViewModel.ParakeetEncoder):
                UpdateRestartState();
                break;
        }
    }

    private void OnBackgroundTapped(object sender, TappedRoutedEventArgs e)
    {
        if (e.OriginalSource is DependencyObject obj && IsInsideComboBox(obj))
            return;
        this.Focus(FocusState.Programmatic);
    }

    private static bool IsInsideComboBox(DependencyObject node)
    {
        while (node is not null)
        {
            if (node is ComboBox) return true;
            node = VisualTreeHelper.GetParent(node);
        }
        return false;
    }

    private void ResetWhileYouSpeak_Click(object sender, RoutedEventArgs e)
    {
        _overlayComposer?.ResetAll();
        _recordingLimitComposer?.ResetAll();
        DeckleSettingsUxSource.Log.SectionReset();
        DeckleSettingsUxSource.Log.SectionResetDetail("While you speak");
    }

    private void UpdateRestartState()
    {
        bool dirty = ViewModel.UseGpu != _startupUseGpu
                  || ViewModel.ParakeetModelDirectory != _startupParakeetFolder
                  || ViewModel.ParakeetEncoder != _startupParakeetEncoder;
        RestartFooter.Visibility = dirty
            ? Visibility.Visible : Visibility.Collapsed;
    }

    private void RestartNow_Click(object sender, RoutedEventArgs e)
    {
        SettingsHost.RestartApp?.Invoke("Deckle.Transcription.Views.TranscriptionPage, Deckle.Transcription.Views");
    }

    private void RestartDiscard_Click(object sender, RoutedEventArgs e)
    {
        DeckleWhispSource.Log.PageDiscardRestartChanges();

        _initializing = true;
        try
        {
            ViewModel.UseGpu = _startupUseGpu;
            ViewModel.ParakeetModelDirectory = _startupParakeetFolder;
            ViewModel.ParakeetEncoder = _startupParakeetEncoder;
        }
        finally
        {
            _initializing = false;
        }

        UpdateRestartState();
    }

    private void ResetAll_Click(object sender, RoutedEventArgs e)
    {
        DeckleWhispSource.Log.PageResetAll();

        foreach (SettingsComposer composer in ResettableComposers().ToList()) composer.ResetAll();
        UpdateRestartState();
    }
}
