using System;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Install;
using Deckle.Localization;

namespace Deckle.Setup;

public sealed partial class RelocatePage : Page
{
    private SetupWindow? _setup;
    private SetupContext? _context;
    private CancellationTokenSource? _cts;
    private DispatcherQueue? _dispatcher;

    public RelocatePage()
    {
        InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        if (e.Parameter is not SetupWindow setup) return;

        _setup      = setup;
        _context    = setup.Context;
        _dispatcher = DispatcherQueue.GetForCurrentThread();

        setup.SetStepHeader(
            Loc.Get("Setup_StepTitle_Relocate"),
            Loc.Get("Setup_StepSubtitle_Relocate"));
        setup.SetBackEnabled(false);
        setup.SetNextEnabled(false);
        setup.SetNextVisible(false);
        setup.SetCancelVisible(true);

        RetryButton.Content = Loc.Get("Setup_Deploy_Retry");

        _cts = new CancellationTokenSource();
        setup.Closed += (_, _) => _cts?.Cancel();

        _ = RelocateAsync();
    }

    private void OnRetryClick(object sender, RoutedEventArgs e)
    {
        ErrorBar.IsOpen = false;
        RelocateProgress.Visibility = Visibility.Visible;
        _ = RelocateAsync();
    }

    private async Task RelocateAsync()
    {
        if (_setup is null || _context is null) return;
        var ct = _cts?.Token ?? CancellationToken.None;

        string source = Path.GetFullPath(AppPaths.UserDataRoot);
        string target = Path.GetFullPath(_context.DataDirectory);

        string workId = WorkId.Next();
        string step = "check";
        bool committed = false;
        try
        {
            SetMarquee(Loc.Get("Setup_Relocate_Checking"));
            long required = await Task.Run(() => DataRootTree.MeasureBytes(source), ct);

            DeckleSetupSource.Log.RelocateStarted(workId);
            DeckleSetupSource.Log.RelocateStartedDetail(source, target, required);

            var drive = new DriveInfo(Path.GetPathRoot(target)!);
            if (drive.AvailableFreeSpace < required)
            {
                DeckleSetupSource.Log.RelocateInsufficientSpaceDetail(
                    drive.Name, required, drive.AvailableFreeSpace);
                Fail(workId, step, "insufficient_space", null,
                    Loc.Format("Setup_Relocate_InsufficientSpace_Format",
                        drive.Name, FormatBytes(required), FormatBytes(drive.AvailableFreeSpace)));
                return;
            }

            step = "gate";
            string exeDir = Path.GetDirectoryName(Environment.ProcessPath!)!;
            string[] running = RunningProcesses.FromFolder(exeDir);
            for (int i = 0; i < 30 && running.Length > 0; i++)
            {
                await Task.Delay(500, ct);
                running = await Task.Run(() => RunningProcesses.FromFolder(exeDir), ct);
            }
            if (running.Length > 0)
            {
                Fail(workId, step, "app_still_running", null, Loc.Get("Setup_Deploy_AppRunning"));
                return;
            }

            step = "copy";
            long startTicks = Environment.TickCount64;
            var relocator = new DataRootRelocator(
                new DataRootTree(),
                new UserDataRootSelection(),
                new DeckleDataRootLauncher());
            var progress = new Progress<DataRootCopyProgress>(
                p => OnCopyProgress(p.CopiedBytes, p.TotalBytes));

            step = "relocate";
            DataRootCopyResult result = await Task.Run(
                () => relocator.Relocate(source, target, required, progress, ct), ct);
            committed = true;

            if (result.SkippedFiles > 0)
                DeckleSetupSource.Log.RelocateFilesSkipped(workId, result.SkippedFiles);
            DeckleSetupSource.Log.RelocateCompleted(workId);
            DeckleSetupSource.Log.RelocateCompletedDetail(
                result.CopiedBytes, result.Files, result.SkippedFiles,
                Environment.TickCount64 - startTicks);

            _setup.Complete(true);
        }
        catch (OperationCanceledException)
        {
            DeckleSetupSource.Log.RelocateCancelled(workId, step);
        }
        catch (Exception ex)
        {
            if (committed) return;
            Fail(workId, step, "threw", ex, ex.Message);
        }
    }

    private void Fail(string workId, string step, string reason, Exception? ex, string display)
    {
        DeckleSetupSource.Log.RelocateFailed(
            workId, reason, step, ex?.GetType().Name ?? "", ex?.Message ?? "");
        RelocateProgress.Visibility = Visibility.Collapsed;
        StatusText.Text = "";
        ErrorBar.Message = Loc.Format("Setup_Relocate_Failed_Format", display);
        ErrorBar.IsOpen = true;
    }

    private void OnCopyProgress(long copied, long total)
    {
        if (_dispatcher is null) return;
        _dispatcher.TryEnqueue(() =>
        {
            RelocateProgress.IsIndeterminate = false;
            RelocateProgress.Minimum = 0;
            RelocateProgress.Maximum = 1;
            RelocateProgress.Value = total > 0 ? (double)copied / total : 1;
            StatusText.Text = Loc.Format(
                "Setup_Install_Progress_WithTotal_Format",
                FormatBytes(copied),
                FormatBytes(total),
                (total > 0 ? (double)copied / total : 1).ToString("P0", CultureInfo.CurrentCulture));
        });
    }

    private void SetMarquee(string status)
    {
        RelocateProgress.IsIndeterminate = true;
        StatusText.Text = status;
    }

    private static string FormatBytes(long bytes)
    {
        if (bytes < 1024)               return $"{bytes} B";
        if (bytes < 1024L * 1024)       return $"{bytes / 1024.0:F1} KB";
        if (bytes < 1024L * 1024 * 1024) return $"{bytes / 1024.0 / 1024.0:F0} MB";
        return $"{bytes / 1024.0 / 1024.0 / 1024.0:F2} GB";
    }
}
