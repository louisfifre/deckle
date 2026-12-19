using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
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

public sealed partial class UpdateDownloadPage : Page
{
    private SetupWindow? _setup;
    private SetupContext? _context;
    private CancellationTokenSource? _cts;
    private DispatcherQueue? _dispatcher;

    public UpdateDownloadPage()
    {
        InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        if (e.Parameter is not SetupWindow setup) return;

        _setup      = setup;
        _context    = setup.Context;
        _dispatcher = DispatcherQueue.GetForCurrentThread();

        setup.SetBackEnabled(false);
        setup.SetCancelVisible(true);

        RetryButton.Content = Loc.Get("Setup_Deploy_Retry");

        _cts = new CancellationTokenSource();
        setup.Closed += (_, _) => _cts?.Cancel();

        string version = _context.PendingUpdate?.Version ?? "";
        setup.SetStepHeader(
            Loc.Get("Setup_StepTitle_UpdateReady"),
            Loc.Format("Setup_StepSubtitle_UpdateReady_Format", version));
        DownloadProgress.Visibility = Visibility.Collapsed;
        setup.SetNextLabel(Loc.Get("Setup_NextLabel_Install"));
        setup.SetNextVisible(true);
        setup.SetNextEnabled(true);
        setup.NextRequested += OnInstallRequested;
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        if (_setup is not null) _setup.NextRequested -= OnInstallRequested;
    }

    private void OnInstallRequested()
    {
        if (_setup is null) return;
        _setup.NextRequested -= OnInstallRequested;
        _setup.SetStepHeader(
            Loc.Get("Setup_StepTitle_Update"),
            Loc.Get("Setup_StepSubtitle_Update"));
        _setup.SetNextVisible(false);
        _setup.SetNextEnabled(false);
        DownloadProgress.Visibility = Visibility.Visible;
        _ = DownloadAsync();
    }

    private void OnRetryClick(object sender, RoutedEventArgs e)
    {
        ErrorBar.IsOpen = false;
        DownloadProgress.Visibility = Visibility.Visible;
        _ = DownloadAsync();
    }

    private async Task DownloadAsync()
    {
        if (_setup is null || _context is null) return;
        string workId = WorkId.Next();
        if (_context.PendingUpdate is not { } update)
        {
            DeckleSetupSource.Log.UpdateDownloadFailed(workId, "no_pending_update", "resolve", "", "");
            ShowFailed(Loc.Format("Setup_Update_Failed_Format", "no pending update"));
            return;
        }
        var ct = _cts?.Token ?? CancellationToken.None;

        DeckleSetupSource.Log.UpdateDownloadStarted(workId);
        DeckleSetupSource.Log.UpdateDownloadStartedDetail(update.Version, update.ZipUrl, update.ZipSize);

        string? tempDir = null;
        string step = "resolve";
        long startTicks = Environment.TickCount64;
        try
        {
            StatusText.Text = Loc.Get("Setup_Update_Resolving");
            string expectedSha = await ReleaseResolver.GetSha256Async(
                new ReleaseResolver.ResolvedRelease(update.Tag, update.ZipUrl, update.Sha256Url, update.ZipSize), ct);

            tempDir = Path.Combine(Path.GetTempPath(), "Deckle-Update-" + Guid.NewGuid().ToString("N")[..8]);
            Directory.CreateDirectory(tempDir);
            string zipPath = Path.Combine(tempDir, $"Deckle-{update.Tag}.zip");

            step = "download";
            var progress = new Progress<Downloader.DownloadProgress>(OnDownloadProgress);
            var dl = await Downloader.DownloadAsync(update.ZipUrl, zipPath, expectedSha, progress, ct);
            if (!dl.Success)
            {
                DeckleSetupSource.Log.UpdateDownloadFailed(
                    workId, "download_failed", step, "", dl.ErrorMessage ?? "");
                TryDeleteTree(tempDir);
                ShowFailed(Loc.Format("Setup_Update_Failed_Format", dl.ErrorMessage ?? "download failed"));
                return;
            }

            DeckleSetupSource.Log.UpdateDownloadCompleted(
                workId, update.Version, new FileInfo(zipPath).Length, Environment.TickCount64 - startTicks);

            step = "extract";
            SetMarquee(Loc.Get("Setup_Update_Extracting"));
            string payloadDir = Path.Combine(tempDir, "app");
            await Task.Run(() =>
            {
                Directory.CreateDirectory(payloadDir);
                ZipFile.ExtractToDirectory(zipPath, payloadDir, overwriteFiles: true);
                File.Delete(zipPath);
            }, ct);

            string? newExe = FindDeckleExe(payloadDir);
            if (newExe is null)
            {
                DeckleSetupSource.Log.UpdateDownloadFailed(workId, "exe_missing", step, "", payloadDir);
                TryDeleteTree(tempDir);
                ShowFailed(Loc.Format("Setup_Update_Failed_Format", Loc.Get("Setup_Update_PayloadMissingExe")));
                return;
            }

            step = "handoff";
            SetMarquee(Loc.Get("Setup_Update_HandingOff"));
            _context.CleanupDirectory = tempDir;
            LaunchUpdateApply(newExe, _context.InstallDirectory, tempDir);

            DeckleSetupSource.Log.UpdateHandoff();
            DeckleSetupSource.Log.UpdateHandoffDetail(newExe, tempDir);

            _setup.Complete(true);
        }
        catch (OperationCanceledException)
        {
            DeckleSetupSource.Log.UpdateDownloadCancelled(workId, step);
            if (tempDir is not null) TryDeleteTree(tempDir);
        }
        catch (Exception ex)
        {
            if (tempDir is not null) TryDeleteTree(tempDir);
            DeckleSetupSource.Log.UpdateDownloadFailed(workId, "threw", step, ExceptionTypeName.Of(ex), ex.Message);
            ShowFailed(Loc.Format("Setup_Update_Failed_Format", ex.Message));
        }
    }

    private static void LaunchUpdateApply(string newExe, string installDir, string tempDir)
    {
        var psi = new ProcessStartInfo(newExe)
        {
            UseShellExecute  = false,
            WorkingDirectory = Path.GetDirectoryName(newExe)!,
        };
        psi.ArgumentList.Add("--update-apply");
        psi.ArgumentList.Add("--target");
        psi.ArgumentList.Add(installDir);
        psi.ArgumentList.Add("--cleanup");
        psi.ArgumentList.Add(tempDir);
        psi.ArgumentList.Add("--wait-pid");
        psi.ArgumentList.Add(Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        using Process child = Process.Start(psi)!;
        DeckleSetupSource.Log.ChildProcessLaunchedDetail("update_apply", child.Id, newExe);
    }

    private static string? FindDeckleExe(string root)
    {
        string direct = Path.Combine(root, "Deckle.exe");
        if (File.Exists(direct)) return direct;

        return Directory.EnumerateFiles(root, "Deckle.exe", SearchOption.AllDirectories)
            .OrderBy(path => path.Count(c => c == Path.DirectorySeparatorChar))
            .FirstOrDefault();
    }

    private void OnDownloadProgress(Downloader.DownloadProgress p)
    {
        if (_dispatcher is null) return;
        _dispatcher.TryEnqueue(() =>
        {
            if (p.Percent is double pct)
            {
                DownloadProgress.IsIndeterminate = false;
                DownloadProgress.Minimum = 0;
                DownloadProgress.Maximum = 1;
                DownloadProgress.Value   = pct;
                StatusText.Text = Loc.Format(
                    "Setup_Install_Progress_WithTotal_Format",
                    FormatBytes(p.BytesDownloaded),
                    FormatBytes(p.TotalBytes ?? 0),
                    pct.ToString("P0", CultureInfo.CurrentCulture));
            }
            else
            {
                DownloadProgress.IsIndeterminate = true;
                StatusText.Text = Loc.Format(
                    "Setup_Install_Progress_NoTotal_Format", FormatBytes(p.BytesDownloaded));
            }
        });
    }

    private void SetMarquee(string status)
    {
        DownloadProgress.IsIndeterminate = true;
        StatusText.Text = status;
    }

    private void ShowFailed(string message)
    {
        DownloadProgress.Visibility = Visibility.Collapsed;
        StatusText.Text = "";
        ErrorBar.Message = message;
        ErrorBar.IsOpen = true;
    }

    private static void TryDeleteTree(string dir)
    {
        try { if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true); }
        catch (Exception ex)
        {
            DeckleSetupSource.Log.BestEffortFailedDetail("delete_temp", dir, ExceptionTypeName.Of(ex), ex.Message);
        }
    }

    private static string FormatBytes(long bytes)
    {
        if (bytes < 1024)               return $"{bytes} B";
        if (bytes < 1024L * 1024)       return $"{bytes / 1024.0:F1} KB";
        if (bytes < 1024L * 1024 * 1024) return $"{bytes / 1024.0 / 1024.0:F0} MB";
        return $"{bytes / 1024.0 / 1024.0 / 1024.0:F2} GB";
    }
}
