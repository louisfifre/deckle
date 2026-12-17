using Deckle.Contributions;
using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Hosting;
using Deckle.Hosting.SelfCheck;
using Deckle.Vision;
using static Deckle.Hosting.SelfCheck.SelfCheckProcess;

namespace Deckle.Projects.App;

public partial class App
{
    internal const string SelfCheckFlag = "--self-check";

    internal static bool IsSelfCheckMode(string[] args) => Array.IndexOf(args, SelfCheckFlag) >= 0;

    private static readonly SelfCheckWindows Catalog = new(
        Windows: [.. Composition.Walks.Select(w => w.WindowName)],
        WithViews: [.. Composition.Walks.Where(w => w.HasViews).Select(w => w.WindowName)]);

    private static readonly string[] ComposedBySelfCheck =
    [
        "diagnostics: local sinks (log.jsonl, setup.jsonl), written under the run's own root",
        "windows: the Deckle Projects window, created by the same lazy path the app opens it by",
        "projects: sample projects (folders, git repositories, stub script menus) generated under the run's own root, with a terminal that opens nothing and a fixed clock",
    ];

    private static readonly SelfCheckLeftOut[] LeftOutOfSelfCheck =
    [
        new("resident ownership (Local\\Deckle.Projects.Resident)",
            "A resident Deckle Projects holds it. The self-check neither takes it nor waits for it, so it can run beside one."),
        new("copy of the published Deckle's projects, settings, tray",
            "The run's root holds no old Projects folder, and this app has no Settings window nor tray icon."),
    ];

    private async Task RunSelfCheckModeAsync(string[] args)
    {
        int flag = Array.IndexOf(args, SelfCheckFlag);
        string? outputFolder = flag + 1 < args.Length ? args[flag + 1] : null;

        SelfCheckGateResult gate = SelfCheckDataRootGate.Evaluate(
            Environment.GetEnvironmentVariable(AppPaths.DataRootEnvVar), DefaultDataRoot.Resolve());

        string? only = SelfCheckTarget.ReadArgument(args);
        SelfCheckCapture.UseArguments(args);
        string targetReason = "";
        SelfCheckTarget? target = only is null ? null : SelfCheckTarget.Parse(only, Catalog, out targetReason);

        if (!gate.Allowed || string.IsNullOrWhiteSpace(outputFolder) || (only is not null && target is null))
        {
            string reason = !gate.Allowed ? gate.Reason
                : string.IsNullOrWhiteSpace(outputFolder) ? "No output folder: usage is --self-check <output-folder> [--only <target>]."
                : targetReason;
            WriteRefusal(outputFolder, reason);
            TerminateWithoutExitHandlers(Refused);
            return;
        }

        var report = new SelfCheckReport
        {
            Version = ProcessVersion.Display(),
            Build = BuildConfiguration,
            DataRoot = AppPaths.UserDataRoot,
            StartedAt = DateTimeOffset.Now,
            Composed = [.. ComposedBySelfCheck],
            LeftOut = [.. LeftOutOfSelfCheck],
            Only = target?.Name,
            RequiredWindows = Catalog.Windows,
        };

        try
        {
            Directory.CreateDirectory(outputFolder);
            await RunSelfCheckAsync(report, outputFolder, target);
            report.Completed = true;
            report.Current = null;
        }
        catch (Exception ex)
        {
            report.Fatal = $"{ExceptionTypeName.Of(ex)}: {ex.Message}";
        }
        finally
        {
            DiagnosticsHost.Flush(FlushDeadline);
            try
            {
                report.Errors = SelfCheckLogReader.ReadSevereFromFile(
                    Path.Combine(AppPaths.DiagnosticsDirectory, DiagnosticsFiles.Log));
            }
            catch (Exception ex)
            {
                report.Fatal ??= $"The run's log could not be read: {ExceptionTypeName.Of(ex)}: {ex.Message}";
            }
            try { report.Save(outputFolder); }
            catch (Exception ex) { report.Fatal ??= $"The report could not be written: {ExceptionTypeName.Of(ex)}"; }
        }

        report.Judge();
        Environment.Exit(report.Outcome == "passed" ? Passed : Failed);
    }

    private async Task RunSelfCheckAsync(SelfCheckReport report, string outputFolder, SelfCheckTarget? target)
    {
        void Step(string name)
        {
            report.Current = name;
            report.Save(outputFolder);
        }

        Step("foundation");
        StartDiagnostics();
        ContributionHost host = EnsureHost();
        host.Compose();

        string captures = Path.Combine(outputFolder, "captures");
        InterfaceCaptureRun run = InterfaceCaptureRun.Begin(DateTimeOffset.Now, captures);

        foreach (var walk in host.Walks)
        {
            if (target is not null && target.Window != walk.WindowName) continue;
            Step(walk.WindowName);
            await walk.Run(new ProjectsWalkContext(host, report, run, outputFolder, target?.View, Step));
        }

        run.Complete();
    }
}
