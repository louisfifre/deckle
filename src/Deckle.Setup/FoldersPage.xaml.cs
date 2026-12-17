using System;
using System.Collections.Generic;
using System.IO;
using Deckle.Diagnostics;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Windows.Storage.Pickers;
using Deckle.Install;
using Deckle.Localization;

namespace Deckle.Setup;

public sealed partial class FoldersPage : Page
{
    private SetupWindow? _setup;
    private SetupContext? _context;

    private long _payloadBytes;

    public FoldersPage()
    {
        InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        if (e.Parameter is not SetupWindow setup) return;

        _setup   = setup;
        _context = setup.Context;

        setup.SetStepHeader(
            Loc.Get("Setup_StepTitle_Folders"),
            Loc.Get("Setup_StepSubtitle_Folders"));
        setup.SetCurrentStep(SetupStep.Location);
        setup.SetBackEnabled(true);
        setup.SetNextLabel(Loc.Get("Setup_NextLabel_Continue"));
        setup.SetNextVisible(true);
        setup.SetCancelVisible(true);
        setup.NextRequested += OnNextRequested;
        setup.BackRequested += OnBackRequested;

        BrowseAppButton.Content  = Loc.Get("Common_Browse");
        BrowseDataButton.Content = Loc.Get("Common_Browse");

        setup.SetTotalEstimate(InstallPlan.DescribeTotal(_context));

        RefreshPaths();
        setup.SetNextEnabled(false);
        _ = MeasurePayloadAndRefreshAsync(_context.SourceDirectory);
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        if (_setup is null) return;
        _setup.NextRequested -= OnNextRequested;
        _setup.BackRequested -= OnBackRequested;
    }

    private void OnBackRequested()
    {
        if (_setup is null) return;
        if (_setup.Body.CanGoBack) _setup.Body.GoBack();
    }

    private async void OnBrowseAppClick(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        string? picked = await PickFolderAsync();
        if (picked is null || _context is null) return;
        _context.InstallDirectory = FolderSafety.OwnFolderUnder(picked);
        RefreshPaths();
        RefreshSpace();
    }

    private async void OnBrowseDataClick(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        string? picked = await PickFolderAsync();
        if (picked is null || _context is null) return;
        _context.DataDirectory = FolderSafety.OwnFolderUnder(picked);
        RefreshPaths();
        RefreshSpace();
    }

    private async System.Threading.Tasks.Task<string?> PickFolderAsync()
    {
        if (_setup is null) return null;
        var picker = new FolderPicker { SuggestedStartLocation = PickerLocationId.ComputerFolder };
        picker.FileTypeFilter.Add("*");

        IntPtr hwnd = WinRT.Interop.WindowNative.GetWindowHandle(_setup);
        WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);

        var folder = await picker.PickSingleFolderAsync();
        return folder?.Path;
    }

    private void RefreshPaths()
    {
        if (_context is null) return;
        AppPathText.Text  = _context.InstallDirectory;
        DataPathText.Text = _context.DataDirectory;
    }

    private async Task MeasurePayloadAndRefreshAsync(string sourceDirectory)
    {
        long payloadBytes = await Task.Run(() => DirectorySize(sourceDirectory));
        if (!ReferenceEquals(_setup?.Body.Content, this))
            return;

        _payloadBytes = payloadBytes;
        RefreshSpace();
    }

    private void RefreshSpace()
    {
        if (_setup is null || _context is null) return;

        var needed = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        void Add(string dir, long bytes)
        {
            string? root = Path.GetPathRoot(Path.GetFullPath(dir));
            if (root is null) return;
            needed[root] = needed.TryGetValue(root, out long prior) ? prior + bytes : bytes;
        }
        Add(_context.InstallDirectory, _payloadBytes);
        Add(_context.DataDirectory, InstallPlan.PendingBytes(_context));

        bool allFit = true;
        var lines = new List<string>();
        foreach (var (root, bytes) in needed)
        {
            long free;
            try { free = new DriveInfo(root).AvailableFreeSpace; }
            catch (Exception ex)
            {
                free = -1;
                DeckleSetupSource.Log.BestEffortFailedDetail("free_space", root, ExceptionTypeName.Of(ex), ex.Message);
            }
            bool fits = free >= bytes;
            allFit &= fits;
            lines.Add(Loc.Format("Setup_Folders_DriveLine_Format",
                root, ByteSizeFormatter.Format(bytes),
                free >= 0 ? ByteSizeFormatter.Format(free) : Loc.Get("Setup_Folders_DriveUnknown")));
        }

        SpaceBar.Message  = string.Join("\n", lines);
        SpaceBar.Severity = allFit ? InfoBarSeverity.Informational : InfoBarSeverity.Error;
        _setup.SetNextEnabled(allFit);
    }

    private static long DirectorySize(string dir)
    {
        long total = 0;
        try
        {
            foreach (string file in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
                total += new FileInfo(file).Length;
        }
        catch (Exception ex)
        {
            DeckleSetupSource.Log.BestEffortFailedDetail("measure_folder", dir, ExceptionTypeName.Of(ex), ex.Message);
        }
        return total;
    }

    private void OnNextRequested()
    {
        if (_setup is null || _context is null) return;

        _context.Location = _context.DataDirectory;

        DeckleSetupSource.Log.FoldersChosen();
        DeckleSetupSource.Log.FoldersChosenDetail(_context.InstallDirectory, _context.DataDirectory);

        _setup.Body.Navigate(typeof(DeployPage), _setup);
    }
}
