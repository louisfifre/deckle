using System.Collections.Specialized;
using System.ComponentModel;
using Deckle.Catalog;
using Deckle.Localization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;

namespace Deckle.Autocorrect.Views;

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

        ViewModel.ExcludedWords.CollectionChanged += OnExclusionsChanged;
        ViewModel.PropertyChanged += OnViewModelChanged;
        RefreshExclusionsVisibility();
    }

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
        ViewModel.Load();
        RefreshExclusionsVisibility();
        DeclaredWordsCard.Visibility = AutocorrectSettingsModule.TranscriptionLexiconPresent
            ? Visibility.Visible
            : Visibility.Collapsed;

        AutocorrectSettingsModule.ParagraphCorrectionSetupChanged -= OnParagraphSetupChanged;
        AutocorrectSettingsModule.ParagraphCorrectionSetupChanged += OnParagraphSetupChanged;
        RefreshParagraphSection();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        AutocorrectSettingsModule.ParagraphCorrectionSetupChanged -= OnParagraphSetupChanged;
    }

    private void DeclaredWords_Click(object sender, RoutedEventArgs e) =>
        SettingsNavigation.GoToPage?.Invoke(AutocorrectSettingsModule.TranscriptionLexiconPageTag);

    private void ParagraphSetup_Click(object sender, RoutedEventArgs e)
    {
        if (AutocorrectSettingsModule.ParagraphCorrectionSetupPageTag is { } tag)
            SettingsNavigation.GoToPage?.Invoke(tag);
    }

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

    private void OnExclusionsChanged(object? sender, NotifyCollectionChangedEventArgs e)
        => RefreshExclusionsVisibility();

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(AutocorrectViewModel.Enabled))
        {
            RefreshExclusionsVisibility();
            RefreshParagraphSection();
        }
        else if (e.PropertyName is nameof(AutocorrectViewModel.ParagraphCorrection))
            RefreshParagraphSection();
    }

    private void ExclusionBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != Windows.System.VirtualKey.Enter) return;
        e.Handled = true;
        ViewModel.ExcludeWordCommand.Execute(null);
    }

    private void RefreshExclusionsVisibility()
    {
        ExclusionsSection.Visibility =
            ViewModel.Enabled ? Visibility.Visible : Visibility.Collapsed;
    }
}
