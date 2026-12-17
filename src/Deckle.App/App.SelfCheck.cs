using Deckle.App.SelfCheck;
using Deckle.Hosting.SelfCheck;
using static Deckle.Hosting.SelfCheck.SelfCheckCapture;
using static Deckle.Hosting.SelfCheck.SelfCheckProcess;
using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Diagnostics.Logging;
using Deckle.Vision;

namespace Deckle.App;

public partial class App
{
    internal const string SelfCheckFlag = "--self-check";

    internal static bool IsSelfCheckMode(string[] args) => Array.IndexOf(args, SelfCheckFlag) >= 0;

    private static readonly string[] ComposedBySelfCheck =
    [
        "diagnostics: local sinks (log.jsonl), application log, log window sink",
        "module registry and presence flags (a fresh root has no choice, so every module is present)",
        "settings surface: host hooks and every module's pages and search entries, as the resident app registers them",
        "theme from the settings of the run's own root",
        "windows: Settings, Log, Transcribe and rewrite, Paste to folder, created by the same lazy paths the tray uses",
        "HUD and transcript panel, placed off every monitor, with a message-only host and a cursor signal of their own (App.SelfCheck.Hud.cs)",
        "tray menu (on demand, --only tray-menu): a tray menu host of its own, opened 20 times on an anchor straddling the primary monitor's taskbar edge, on the real desktop (App.SelfCheck.TrayMenu.cs)",
        "microphone: one shared open and close through MicrophoneCapture.Probe",
        "interface capture: the walk and the WindowSnapshot of the interface capture",
    ];

    private static readonly SelfCheckLeftOut[] LeftOutOfSelfCheck =
    [
        new("resident ownership (Local\\Deckle.Resident)",
            "The resident app holds it. The self-check neither takes it nor waits for it, so it can run beside the resident app."),
        new("crash supervisor (Program.Main)",
            "The supervisor swallows the child's exit code and relaunches it. The self-check runs unsupervised so a crash exit code reaches the caller."),
        new("transcription engine, speech engine",
            "They need a speech model, open the audio device and load the GPU. The Dictation pages must render without them: if one cannot, it fails."),
        new("ambient engine",
            "Starting it captures the screen and talks to the Hue bridge."),
        new("trackpad, precision scroll, mouse wheel, input host",
            "Raw input devices and hooks that change how the pointer behaves."),
        new("autocorrect",
            "A global keyboard hook that injects text into other applications."),
        new("paragraph rewrite",
            "Foreground and UI Automation probes of other applications."),
        new("foreground watcher, taskbar cover",
            "A WinEvent hook on every foreground change, and the real taskbar's opacity."),
        new("taskbar tray icons, taskbar engines",
            "The tray icons write the user's notify icon settings and keep a registry watcher on that key; the engines inject a DLL into the real explorer and Start menu host. The Taskbar page still opens, and its switches are never touched."),
        new("orchestration",
            "A WMI subscription on process starts."),
        new("Anytype backend and MCP",
            "Starts a local server and opens the maintainer's space."),
        new("hotkeys, tray icon and menus, and the resident's message-only host and cursor signal",
            "Global hotkeys and the shell icon belong to the resident app: a second set would answer every press twice."),
        new("HUD overlay cards",
            "Transient cards the overlay manager stacks above the HUD; they share the HUD's shell, which the HUD step photographs."),
        new("update checks",
            "They reach the network, and a toast would follow."),
        new("notifications dispatcher and toast channel",
            "A self-check shows no toast."),
        new("telemetry, network status emitter, crash dump report",
            "Datasets and observers nobody asked this run for."),
        new("dictation recovery, speech repair offer, command-line flags (--settings, data root cleanup)",
            "They act on the take or the data of a resident run."),
    ];

    private bool TryEnterSelfCheckMode()
    {
        string[] args = Environment.GetCommandLineArgs();
        if (!IsSelfCheckMode(args)) return false;

        _ = RunSelfCheckModeAsync(args);
        return true;
    }

    private async Task RunSelfCheckModeAsync(string[] args)
    {
        int flag = Array.IndexOf(args, SelfCheckFlag);
        string? outputFolder = flag + 1 < args.Length ? args[flag + 1] : null;

        SelfCheckGateResult gate = SelfCheckDataRootGate.Evaluate(
            Environment.GetEnvironmentVariable(AppPaths.DataRootEnvVar), DefaultDataRoot.Resolve());

        string? only = SelfCheckTarget.ReadArgument(args);
        SelfCheckCapture.UseArguments(args);
        string targetReason = "";
        SelfCheckTarget? target = only is null ? null : SelfCheckTarget.Parse(only, SelfCheckWindowCatalog.Published, out targetReason);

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
            Version = CurrentDisplayVersion(),
            Build = BuildConfiguration,
            DataRoot = AppPaths.UserDataRoot,
            StartedAt = DateTimeOffset.Now,
            Composed = [.. ComposedBySelfCheck],
            LeftOut = [.. LeftOutOfSelfCheck],
            Only = target?.Name,
            RequiredWindows = SelfCheckWindowCatalog.Published.Windows,
            RequiresMicrophone = true,
        };

        int code;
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
            AppDiagnosticsBootstrap.Flush(ExitFlushDeadline);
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
        code = report.Outcome == "passed" ? Passed : Failed;
        Environment.Exit(code);
    }

    private async Task RunSelfCheckAsync(SelfCheckReport report, string outputFolder, SelfCheckTarget? target)
    {
        void Step(string name)
        {
            report.Current = name;
            report.Save(outputFolder);
        }

        bool Wants(string window) => target is null || target.Window == window;

        Step("foundation");
        PathRedaction.AddRoot(PathRedaction.DataRootToken, AppPaths.UserDataRoot);
        AppDiagnosticsBootstrap.InitializeLocalSinks(AppPaths.DiagnosticsDirectory);
        DeckleAppSource.Log.AppStarting();
        EmitRunIdentity();
        OperationalLogAdmission.Configure(
            activity => LoggingSettingsService.Instance.Current.Verbosity(activity));
        var context = new StartupContext();
        RegisterModulesAndReadPresence(context);
        AppDiagnosticsBootstrap.InitializeOperationalSinks(AppPaths.DiagnosticsDirectory);
        AppDiagnosticsBootstrap.CompleteBoot();

        Step("settings_surface");
        WireSettingsSurface(context);
        ApplyTheme(Settings.SettingsService.Instance.Current.Appearance.Theme);
        Settings.SettingsService.Instance.Current.Developer.DeveloperMode = true;
        Settings.SettingsService.Instance.Save();

        using (var self = System.Diagnostics.Process.GetCurrentProcess())
        {
            report.Perf = new SelfCheckPerf
            {
                StartupReadyMs = (long)(DateTime.Now - self.StartTime).TotalMilliseconds,
            };
        }

        if (target is null)
        {
            Step("microphone");
            report.Microphone = await ProbeMicrophoneForSelfCheckAsync();
            report.Save(outputFolder);
        }

        string captures = Path.Combine(outputFolder, "captures");
        InterfaceCaptureRun run = InterfaceCaptureRun.Begin(DateTimeOffset.Now, captures);

        if (Wants("settings"))
        {
            SeedRewritingSample(whileSpeaking: true);
            SeedAutocorrectOn();

            Step("settings");
            Settings.SettingsWindow settings = EnsureSettingsWindow();
            OffscreenWindow.ShowInactive(settings);
            await WaitUntilLoadedAsync(settings);
            string? onlyPage = target?.View;
            var offered = new List<string>();
            if (onlyPage is null)
                report.Surfaces.Add(await CaptureWindowFrameAsync(run, settings, "settings", "window", null, true, 0));

            string currentPage = "";
            string currentLabel = "";
            await settings.WalkPagesAsync(
                async visit =>
                {
                    string slug = InterfaceCaptureNames.PageSlug(visit.Tag);
                    (int closed, int left) = await CloseTransientPopupsAsync(settings);
                    SelfCheckSurface surface = new("settings", slug, visit.Label, visit.Loaded, visit.LoadMs, null,
                        closed, left, "page-render");
                    if (visit.Loaded && settings.CurrentPage is { } page)
                    {
                        try
                        {
                            ElementImage.Result image = await ElementImage.CapturePageAsync(
                                page, Path.Combine(captures, $"settings-{slug}"));
                            string[] files = [.. image.Files.Select(f => Path.GetRelativePath(outputFolder, f))];
                            surface = surface with
                            {
                                Png = files[0],
                                Parts = files.Length > 1 ? files : null,
                                Width = image.Width,
                                Height = image.Height,
                            };
                        }
                        catch (Exception ex)
                        {
                            surface = surface with { Error = $"{ExceptionTypeName.Of(ex)}: {ex.Message}" };
                        }
                    }
                    report.Surfaces.Add(surface);
                    Step($"settings/{slug} done");
                },
                starting: (tag, label) =>
                {
                    currentPage = InterfaceCaptureNames.PageSlug(tag);
                    currentLabel = label;
                    Step($"settings/{currentPage} ({currentLabel})");
                },
                only: onlyPage is null ? null : tag =>
                {
                    string slug = InterfaceCaptureNames.PageSlug(tag);
                    offered.Add(slug);
                    return slug == onlyPage;
                });
            if (onlyPage is not null && !offered.Contains(onlyPage)) report.Views = offered;

            if (onlyPage is null or "llm")
            {
                Step("settings/llm-open");
                await CaptureRewritingOpenAsync(report, settings, outputFolder, captures,
                    whileSpeaking: true, "llm-open", "Rewriting (steps open)");
                CheckStepRemoveButtonsInsidePanel(settings);
                Step("settings/llm-at-stop");
                await CaptureRewritingOpenAsync(report, settings, outputFolder, captures,
                    whileSpeaking: false, "llm-at-stop", "Rewriting (at Stop, first step removed, a step added)",
                    RemoveFirstStepThenAddOne);
            }

            if (onlyPage is null or "diagnostics")
            {
                Step("settings/diagnostics-open");
                await CaptureDiagnosticsOpenAsync(report, settings, outputFolder, captures);
            }
        }

        if (Wants("log"))
        {
            Step("log");
            await OpenAndCaptureAsync(report, run, outputFolder, "log", EnsureLogWindow);

            LogWindow log = EnsureLogWindow();
            log.ScrollToBottomForCapture();
            await Task.Delay(300);
            report.Surfaces.Add(await CaptureWindowFrameAsync(
                run, log, "log", "end", null, loaded: true, ms: 0));

            log.SetDetailShownForCapture(true);
            await Task.Delay(300);
            report.Surfaces.Add(await CaptureWindowFrameAsync(
                run, log, "log", "detail", null, loaded: true, ms: 0));
            log.ScrollToBottomForCapture();
            await Task.Delay(800);
            log.ScrollToBottomForCapture();
            await Task.Delay(300);
            report.Surfaces.Add(await CaptureWindowFrameAsync(
                run, log, "log", "detail-end", null, loaded: true, ms: 0));
            report.Save(outputFolder);
        }

        if (Wants("transcribe-rewrite"))
        {
            Step("transcribe-rewrite");
            await OpenAndCaptureAsync(report, run, outputFolder, "transcribe-rewrite", EnsureTranscribeRewriteWindow);
            TranscribeRewriteWindow transcribe = EnsureTranscribeRewriteWindow();
            string? onlyState = target?.View;
            string[] views = [.. TranscribeRewriteWindow.CaptureStates, "long"];
            if (onlyState is not null && !views.Contains(onlyState))
                report.Views = [.. views];
            else
            {
                foreach (string state in TranscribeRewriteWindow.CaptureStates)
                {
                    if (onlyState is not null && state != onlyState) continue;
                    Step($"transcribe-rewrite/{state}");
                    transcribe.ShowStateForCapture(state);
                    await Task.Delay(600);
                    report.Surfaces.Add(await CaptureWindowFrameAsync(
                        run, transcribe, "transcribe-rewrite", state, null, loaded: true, ms: 0));
                }
                if (onlyState is null or "long")
                {
                    Step("transcribe-rewrite/long");
                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    string timing = await transcribe.MeasureLongTranscriptAsync();
                    report.Surfaces.Add(await CaptureWindowFrameAsync(
                        run, transcribe, "transcribe-rewrite", "long", timing,
                        loaded: true, ms: clock.ElapsedMilliseconds));
                }
                transcribe.ShowStateForCapture(TranscribeRewriteWindow.EmptyState);
            }
            report.Save(outputFolder);
        }

        if (Wants("paste-to-folder"))
        {
            Step("paste-to-folder");
            await OpenAndCaptureAsync(report, run, outputFolder, "paste-to-folder", EnsurePasteWindow);
            Paste.Views.PasteWindow paste = EnsurePasteWindow();
            string? onlyState = target?.View;
            IReadOnlyList<string> states = Paste.Views.PasteWindow.CaptureStates;
            if (onlyState is not null && !states.Contains(onlyState))
                report.Views = [.. states];
            else
            {
                foreach (string state in states)
                {
                    if (onlyState is not null && state != onlyState) continue;
                    Step($"paste-to-folder/{state}");
                    paste.ShowStateForCapture(state);
                    await Task.Delay(600);
                    report.Surfaces.Add(await CaptureWindowFrameAsync(
                        run, paste, "paste-to-folder", state, null, loaded: true, ms: 0));
                }
                if (states.Count > 0) paste.ShowStateForCapture(states[0]);
            }
            report.Save(outputFolder);
        }

        if (Wants("hud"))
        {
            Step("hud");
            await CaptureHudAsync(report, run, outputFolder);
        }

        if (target?.Window == "tray-menu")
        {
            Step("tray-menu");
            await MeasureTrayMenuAsync(report, outputFolder);
        }

        if (target is null)
        {
            Step("icons");
            await CaptureTaskbarIconsAsync(report, captures, outputFolder);
        }

        report.Perf!.Footprint = SelfCheckFootprint.Read();
        if (target is null && Environment.GetEnvironmentVariable(BenchDictationEnvVar) is { Length: > 0 })
        {
            Step("dictation");
            report.Perf.Dictation = await MeasureDictationForBenchAsync();
            report.Perf.FootprintAfterDictation = SelfCheckFootprint.Read();
        }

        run.Complete();
        Settings.SettingsService.Instance.Flush();
    }

    private static async Task<SelfCheckMicrophone> ProbeMicrophoneForSelfCheckAsync()
    {
        Audio.ProbeResult probe = await Task.Run(() => new Audio.MicrophoneCapture().Probe(""));
        SelfCheckMicrophone outcome = SelfCheckMicrophoneOutcome.From(
            probe.Ok, probe.Stage, probe.Kind,
            Audio.MicrophoneCapture.ErrorName(probe.ErrorCode),
            Audio.MicrophoneCapture.FormatErrorCode(probe.ErrorCode));

        if (outcome.Outcome is SelfCheckMicrophone.LoadFailed or SelfCheckMicrophone.InitializeFailed)
            Audio.DeckleAudioSource.Log.MicrophoneOpenFailed(
                "self_check", probe.Stage ?? "open", outcome.ErrorCode, outcome.ErrorName, "", "");
        return outcome;
    }

}
