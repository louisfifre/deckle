using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Deckle.Anytype;
using Deckle.Diagnostics;
using Deckle.Install;
using Deckle.Modules;
using Deckle.Localization;

namespace Deckle.Setup;

public sealed partial class DeployPage : Page
{
    private SetupWindow? _setup;
    private SetupContext? _context;
    private DispatcherQueue? _dispatcher;

    public DeployPage()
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
            Loc.Get(setup.Context.UpdateMode ? "Setup_StepTitle_UpdateApply" : "Setup_StepTitle_Deploy"),
            Loc.Get(setup.Context.UpdateMode ? "Setup_StepSubtitle_UpdateApply" : "Setup_StepSubtitle_Deploy"));
        setup.SetCurrentStep(SetupStep.Install);
        setup.SetBackEnabled(false);
        setup.SetNextEnabled(false);
        setup.SetNextVisible(false);
        setup.SetCancelVisible(false);

        RetryButton.Content = Loc.Get("Setup_Deploy_Retry");

        _ = DeployAsync();
    }

    private void OnRetryClick(object sender, RoutedEventArgs e)
    {
        ErrorBar.IsOpen = false;
        DeployProgress.Visibility = Visibility.Visible;
        _ = DeployAsync();
    }

    private async Task DeployAsync()
    {
        if (_setup is null || _context is null) return;
        var context = _context;

        long startTicks = Environment.TickCount64;
        string workId = WorkId.Next();
        string step = "gate";
        DeckleSetupSource.Log.DeployStarted(
            workId, context.UpdateMode, context.InstallDirectory, context.DataDirectory);
        try
        {
            SetStatus(Loc.Get("Setup_Deploy_Checking"));
            if (context.UpdateMode)
            {
                await UpdatePredecessor.WaitForExitAsync(
                    context.PredecessorProcessId,
                    Path.Combine(context.InstallDirectory, "Deckle.exe"));
            }
            string[] running = await Task.Run(() => FindRunning(context));
            if (running.Length > 0)
            {
                DeckleSetupSource.Log.DeployBlockedByRunningApp(workId, running.Length, string.Join(",", running));
                ShowBlocked(Loc.Get("Setup_Deploy_AppRunning"));
                return;
            }

            step = "copy";
            SetStatus(Loc.Get("Setup_Deploy_Copying"));
            long copiedBytes = await Task.Run(() =>
                CopyPayload(context, BackendInstallation.LegacyInstallDirectory));

            step = "integrate";
            SetStatus(Loc.Get("Setup_Deploy_Integrating"));
            await Task.Run(() => Integrate(context, copiedBytes));

            step = "launch";
            SetStatus(Loc.Get("Setup_Deploy_Launching"));
            LaunchInstalled(context);

            DeckleSetupSource.Log.DeployCompleted(workId);
            DeckleSetupSource.Log.DeployCompletedDetail(
                context.InstallDirectory, context.DataDirectory,
                copiedBytes, Environment.TickCount64 - startTicks);

            _setup.Complete(true);
        }
        catch (Exception ex)
        {
            DeckleSetupSource.Log.DeployFailed(
                workId, step, ExceptionTypeName.Of(ex), ex.Message, Environment.TickCount64 - startTicks);
            ShowBlocked(Loc.Format("Setup_Deploy_Failed_Format", ex.Message));
        }
    }

    private static string[] FindRunning(SetupContext context)
    {
        var names = new System.Collections.Generic.SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string name in RunningProcesses.FromFolder(
                     context.InstallDirectory, BackendInstallation.LegacyInstallDirectory))
            names.Add(name);
        if (UninstallEntry.Read() is { } existing
            && !PathsEqual(existing.InstallDir, context.InstallDirectory))
        {
            foreach (string name in RunningProcesses.FromFolder(
                         existing.InstallDir, BackendInstallation.LegacyInstallDirectory))
                names.Add(name);
        }
        return [.. names];
    }

    internal static long CopyPayload(SetupContext context, string preservedDirectory)
    {
        string source = Path.GetFullPath(context.SourceDirectory);
        string target = Path.GetFullPath(context.InstallDirectory);

        if (!FolderSafety.CanWrite(target))
            throw new IOException($"Deckle cannot write to the install folder '{target}'.");
        if (File.Exists(Path.Combine(target, "Deckle.exe")))
        {
            foreach (string entry in Directory.EnumerateFileSystemEntries(target))
            {
                if (string.Equals(Path.GetFileName(entry), "Deckle-Installer.exe",
                        StringComparison.OrdinalIgnoreCase)) continue;
                if (PathsEqual(entry, preservedDirectory)) continue;
                if (Directory.Exists(entry)) Directory.Delete(entry, recursive: true);
                else File.Delete(entry);
            }
        }

        long copied = 0;
        foreach (string file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(source, file);
            string dest = Path.Combine(target, relative);
            if (IsUnder(dest, preservedDirectory)) continue;
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            File.Copy(file, dest, overwrite: true);
            copied += new FileInfo(dest).Length;
        }
        return copied;
    }

    private static void Integrate(SetupContext context, long installedBytes)
    {
        string appExe = Path.Combine(context.InstallDirectory, "Deckle.exe");

        Shortcut.CreateStartMenu(appExe, "Deckle", "Deckle");

        if (context.StubPath is { } stub && File.Exists(stub))
        {
            string uninstaller = Path.Combine(context.InstallDirectory, "Deckle-Installer.exe");
            if (!PathsEqual(stub, uninstaller)) File.Copy(stub, uninstaller, overwrite: true);
            UninstallEntry.Write(
                context.InstallDirectory, PayloadVersion(appExe), uninstaller, installedBytes);
        }

        if (!PathsEqual(context.DataDirectory, InstallPaths.DefaultDataDir))
            UserEnvironment.SetDataRoot(context.DataDirectory);
        else if (UserEnvironment.GetDataRoot() is not null)
            UserEnvironment.ClearDataRoot();

        ModulePresence.SaveUnder(context.DataDirectory, [.. context.SelectedModules]);
    }

    private void LaunchInstalled(SetupContext context)
    {
        string appExe = Path.Combine(context.InstallDirectory, "Deckle.exe");

        // An HKCU\Environment write reaches only processes started after the WM_SETTINGCHANGE round-trip.
        var psi = new ProcessStartInfo(appExe)
        {
            UseShellExecute  = false,
            WorkingDirectory = context.InstallDirectory,
        };
        psi.ArgumentList.Add("--install-continue");
        if (context.UpdateMode) psi.ArgumentList.Add("--after-update");
        if (context.CleanupDirectory is { } cleanup)
        {
            psi.ArgumentList.Add("--cleanup");
            psi.ArgumentList.Add(cleanup);
        }
        if (!PathsEqual(context.DataDirectory, InstallPaths.DefaultDataDir))
            psi.Environment[UserEnvironment.DataRootVariable] = context.DataDirectory;

        using Process child = Process.Start(psi)!;
        DeckleSetupSource.Log.ChildProcessLaunchedDetail("install_continue", child.Id, appExe);
    }

    private static string PayloadVersion(string appExe)
    {
        string? version = FileVersionInfo.GetVersionInfo(appExe).ProductVersion;
        if (string.IsNullOrWhiteSpace(version)) return "0.0.0";
        int plus = version.IndexOf('+');
        return plus > 0 ? version[..plus] : version;
    }

    private static bool PathsEqual(string a, string b) =>
        string.Equals(Path.GetFullPath(a).TrimEnd('\\'), Path.GetFullPath(b).TrimEnd('\\'),
            StringComparison.OrdinalIgnoreCase);

    private static bool IsUnder(string path, string folder)
    {
        string full = Path.GetFullPath(path);
        string prefix = Path.GetFullPath(folder).TrimEnd('\\') + Path.DirectorySeparatorChar;
        return full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }

    private void SetStatus(string text) =>
        _dispatcher?.TryEnqueue(() => StatusText.Text = text);

    private void ShowBlocked(string message)
    {
        _dispatcher?.TryEnqueue(() =>
        {
            DeployProgress.Visibility = Visibility.Collapsed;
            ErrorBar.Message = message;
            ErrorBar.IsOpen  = true;
        });
    }
}
