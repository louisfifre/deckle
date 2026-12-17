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

    public DiagnosticsPage()
    {
        InitializeComponent();
        Header.ResetDetail = Loc.Get("Settings_ResetDiagnosticsDialog_Detail");
        NavigationCacheMode = NavigationCacheMode.Required;

        _logsComposer = new SettingsComposer(LogsHost, ViewModel);
        _logsComposer.Compose(ViewModel.LogsSettings);

        _foldersComposer = new SettingsComposer(FoldersHost, ViewModel);
        _foldersComposer.Compose(ViewModel.FoldersSettings);

        _logsComposer.DirtyChanged += (_, _) => GateResetAll();
        _foldersComposer.DirtyChanged += (_, _) => GateResetAll();

        LoadAndSync();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        LoadAndSync();
    }

    private void LoadAndSync()
    {
        ViewModel.Load();
        GateResetAll();
    }

    private void ResetLogs_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.ResetLogsDefaults();
        DeckleSettingsUxSource.Log.SectionReset();
        DeckleSettingsUxSource.Log.SectionResetDetail("Logs");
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
        bool folders = _foldersComposer?.IsDirty() ?? false;

        LogsSection.IsResetEnabled = logs;
        FoldersSection.IsResetEnabled = folders;
        Header.IsResetAllEnabled = logs || folders;
    }

    private void ResetAllDiagnostics_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.ResetLogsDefaults();
        ViewModel.ResetFoldersDefaults();
    }
}
