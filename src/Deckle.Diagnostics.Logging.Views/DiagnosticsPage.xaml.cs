using System.Collections.Generic;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Deckle.Catalog;
using Deckle.Diagnostics;
using Deckle.Localization;

namespace Deckle.Diagnostics.Logging.Views;

public sealed partial class DiagnosticsPage : Page
{
    public DiagnosticsViewModel ViewModel { get; } = new();

    private SettingsComposer? _logsComposer;
    private SettingsComposer? _foldersComposer;

    private readonly List<(SettingsComposer Composer, DiagnosticsSource Source)> _corpus = new();

    public DiagnosticsPage()
    {
        InitializeComponent();
        Header.ResetDetail = Loc.Get("Settings_ResetDiagnosticsDialog_Detail");
        NavigationCacheMode = NavigationCacheMode.Required;

        _logsComposer = new SettingsComposer(LogsHost, ViewModel);
        _logsComposer.Compose(ViewModel.LogsSettings);

        foreach (DiagnosticsContribution contribution in DiagnosticsRegistry.Contributions)
        {
            DiagnosticsSource source = contribution.Open();
            var composer = new SettingsComposer(CorpusHost, source.Model);
            composer.Compose(source.Settings);
            _corpus.Add((composer, source));
        }
        CorpusSection.Visibility = _corpus.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        _foldersComposer = new SettingsComposer(FoldersHost, ViewModel);
        _foldersComposer.Compose(ViewModel.FoldersSettings);

        foreach (SettingsComposer composer in AllComposers())
            composer.DirtyChanged += (_, _) => GateResetAll();

        LoadAndSync();
    }

    private IEnumerable<SettingsComposer> CorpusComposers() => _corpus.Select(c => c.Composer);

    private IEnumerable<SettingsComposer> AllComposers()
    {
        if (_logsComposer is not null) yield return _logsComposer;
        foreach (SettingsComposer composer in CorpusComposers()) yield return composer;
        if (_foldersComposer is not null) yield return _foldersComposer;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        LoadAndSync();
    }

    private void LoadAndSync()
    {
        ViewModel.Load();
        foreach ((_, DiagnosticsSource source) in _corpus) source.Load();
        GateResetAll();
    }

    private void ResetLogs_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.ResetLogsDefaults();
        DeckleSettingsUxSource.Log.SectionReset();
        DeckleSettingsUxSource.Log.SectionResetDetail("Logs");
    }

    private void ResetCorpus_Click(object sender, RoutedEventArgs e)
    {
        foreach ((SettingsComposer composer, DiagnosticsSource source) in _corpus)
        {
            composer.ResetAll();
            source.TurnOff();
        }
        DeckleSettingsUxSource.Log.SectionReset();
        DeckleSettingsUxSource.Log.SectionResetDetail("Corpus");
    }

    private void ResetFolders_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.ResetFoldersDefaults();
        DeckleSettingsUxSource.Log.SectionReset();
        DeckleSettingsUxSource.Log.SectionResetDetail("Folders");
    }

    private void GateResetAll()
    {
        bool logs = _logsComposer?.IsDirty() ?? false;
        bool corpus = CorpusComposers().Any(c => c.IsDirty());
        bool folders = _foldersComposer?.IsDirty() ?? false;

        LogsSection.IsResetEnabled = logs;
        CorpusSection.IsResetEnabled = corpus;
        FoldersSection.IsResetEnabled = folders;
        Header.IsResetAllEnabled = logs || corpus || folders;
    }

    private void ResetAllDiagnostics_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.ResetLogsDefaults();
        foreach ((SettingsComposer composer, DiagnosticsSource source) in _corpus)
        {
            composer.ResetAll();
            source.TurnOff();
        }
        ViewModel.ResetFoldersDefaults();
    }
}
