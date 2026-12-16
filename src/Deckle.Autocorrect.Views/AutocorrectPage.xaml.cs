using System.ComponentModel;
using Deckle.Catalog;
using Deckle.Localization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace Deckle.Autocorrect.Views;

// Settings page for the Autocorrect module — the family's landing surface.
// Resolved by the Settings NavigationView via the item Tag
// "Deckle.Autocorrect.Views.AutocorrectPage, Deckle.Autocorrect.Views".
//
// Persisted state binds through AutocorrectViewModel — auto-save on every
// change, no OK/Cancel.
public sealed partial class AutocorrectPage : Page
{
    public AutocorrectViewModel ViewModel { get; } = new();

    private SettingsComposer? _settingsComposer;
    private SettingsComposer? _paragraphComposer;

    public AutocorrectPage()
    {
        InitializeComponent();
        NavigationCacheMode = NavigationCacheMode.Required;

        ComposeSettings();

        ViewModel.PropertyChanged += OnViewModelChanged;
    }

    // The composer subscribes to the ViewModel, so the composed toggles reflect
    // Load() and their inline reset with no code-behind sync.
    private void ComposeSettings()
    {
        _settingsComposer = new SettingsComposer(MasterHost, ViewModel);
        _settingsComposer.Compose(ViewModel.AutocorrectSettingsManifest);

        _paragraphComposer = new SettingsComposer(ParagraphHost, ViewModel);
        _paragraphComposer.Compose(ViewModel.ParagraphCorrectionManifest);
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        // The master switch is also flipped from the tray menu: re-pull so a
        // page that sat cached reflects the live model.
        ViewModel.Load();

        AutocorrectSettingsModule.ParagraphCorrectionSetupChanged -= OnParagraphSetupChanged;
        AutocorrectSettingsModule.ParagraphCorrectionSetupChanged += OnParagraphSetupChanged;
        RefreshParagraphSection();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        AutocorrectSettingsModule.ParagraphCorrectionSetupChanged -= OnParagraphSetupChanged;
    }

    private void Lexicon_Click(object sender, RoutedEventArgs e) =>
        SettingsNavigation.GoToPage?.Invoke(AutocorrectSettingsModule.LexiconPageTag);

    private void ParagraphSetup_Click(object sender, RoutedEventArgs e)
    {
        if (AutocorrectSettingsModule.ParagraphCorrectionSetupPageTag is { } tag)
            SettingsNavigation.GoToPage?.Invoke(tag);
    }

    // Raised on the probing thread.
    private void OnParagraphSetupChanged()
    {
        if (DispatcherQueue.HasThreadAccess) RefreshParagraphSection();
        else DispatcherQueue.TryEnqueue(RefreshParagraphSection);
    }

    private void RefreshParagraphSection()
    {
        ParagraphGroup.Visibility = ParagraphCorrectionSection.IsShown(
            AutocorrectSettingsModule.ParagraphCorrectionPresent, ViewModel.Enabled)
            ? Visibility.Visible
            : Visibility.Collapsed;

        ParagraphCorrectionSetup setup = AutocorrectSettingsModule.ParagraphCorrectionSetup?.Invoke()
            ?? ParagraphCorrectionSetup.None;
        ParagraphBarText text = ParagraphCorrectionSection.BarFor(setup);
        string model = AutocorrectSettingsModule.ParagraphCorrectionModel;
        string library = AutocorrectSettingsModule.ResourceLibrary;
        if (text.TitleKey is { } titleKey && text.MessageKey is { } messageKey)
        {
            ParagraphBar.Title = string.Format(Loc.GetFrom(library, titleKey), model);
            ParagraphBar.Message = string.Format(Loc.GetFrom(library, messageKey), model);
        }
        ParagraphBarSetup.Visibility = text.HasAction ? Visibility.Visible : Visibility.Collapsed;
        ParagraphBar.IsOpen = ParagraphCorrectionSection.BarIsShown(ViewModel.ParagraphCorrection, setup);
    }

    // ── No whole-page "Reset all" ─────────────────────────────────────────────
    //
    // The composed settings are the master switch and the paragraph switch, each
    // with its own reset, and a reset never turns a feature on or off
    // (2026-11-07). The header carries no Reset all button.
    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(AutocorrectViewModel.Enabled)
            or nameof(AutocorrectViewModel.ParagraphCorrection))
            RefreshParagraphSection();
    }
}
