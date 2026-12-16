using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Diagnostics.Logging;
using Deckle.Diagnostics.Telemetry;
using Deckle.Hud;
using Deckle.Lighting.Ambient;
using Deckle.Modules;
using Deckle.Setup;
using Deckle.Shell;
using Deckle.Shell.Foreground;
using Deckle.Shell.TaskbarCover;
using Deckle.Shell.TrayMenu;
using Deckle.Transcription;
using Deckle.Transcription.Parakeet;

namespace Deckle.App;

public partial class App
{
    private const string ForegroundWatcherModule = "foreground_watcher";
    private const string TaskbarCoverModule      = "taskbar_cover";
    private const string TaskbarModule           = "taskbar";
    private const string InputHostModule         = "input_host";
    private const string TaskbarWindowsKeyModule = "taskbar_windows_key";

    private const string SkipNotPresent          = "not_present";
    private const string SkipSpeechModelMissing  = "speech_model_missing";

    private const string RefuseForegroundHookFailed = "foreground_hook_failed";

    private static bool ParakeetModelPresent()
    {
        TranscriptionSettingsService settings = TranscriptionSettingsService.Instance;
        EngineSettings engine = settings.Current.Engine;
        return ParakeetModelCatalog.IsPresent(
            engine.ParakeetModelDirectory, settings.ResolveModelsDirectory(), engine.ParakeetEncoder);
    }

    private void InitializeStartupModules(StartupContext context)
    {
        string? engineSkip =
            !context.TranscriptionPresent ? SkipNotPresent
            : ParakeetModelPresent()      ? null
            : SkipSpeechModelMissing;
        if (engineSkip is null)
        {
            context.Compose(ModuleIds.Transcription, () =>
            {
                var host = new AppTranscriptionEngineHost();
                _engine = new TranscriptionEngine(
                    host,
                    new ParakeetBackend(host),
                    recovery: new DictationRecoveryStore(AppPaths.DictationRecoveryFilePath),
                    takeAudio: new TakeAudioRecoveryStore(AppPaths.TakeAudioRecoveryFilePath));
            });
        }
        else
        {
            context.Skip(ModuleIds.Transcription, engineSkip);
            if (engineSkip != SkipNotPresent)
                UserIncidentRegistry.Instance.Open(UserIncidents.SpeechModel, engineSkip);
        }
        if (context.AmbientPresent)
            context.Compose(ModuleIds.Ambient, () =>
                _ambientEngine = new AmbientEngine(new AppAmbientEngineHost()));
        else
            context.Skip(ModuleIds.Ambient, SkipNotPresent);

        if (context.TrackpadPresent)
            context.Compose(ModuleIds.Trackpad, InitializeTrackpad);
        else
            context.Skip(ModuleIds.Trackpad, SkipNotPresent);

        context.ComposeOrRefuse(ForegroundWatcherModule, RefuseForegroundHookFailed, () =>
        {
            _foregroundWatcher = new ForegroundWatcher();
            return _foregroundWatcher.Start();
        });

        context.Compose(TaskbarCoverModule, InitializeTaskbarCover);

        context.Compose(TaskbarModule, InitializeTaskbar);

        context.Compose(InputHostModule, InitializeInputHost);

        if (context.PrecisionScrollPresent)
            context.Compose(ModuleIds.PrecisionScroll, InitializePrecisionScroll);
        else
            context.Skip(ModuleIds.PrecisionScroll, SkipNotPresent);

        if (context.OrchestrationPresent)
            context.Compose(ModuleIds.Orchestration, InitializeOrchestration);
        else
            context.Skip(ModuleIds.Orchestration, SkipNotPresent);

        if (context.RewritePresent)
            context.Compose(ModuleIds.Rewrite, InitializeParagraphRewrite);
        else
            context.Skip(ModuleIds.Rewrite, SkipNotPresent);

        context.Compose(TaskbarWindowsKeyModule, InitializeTaskbarWindowsKey);

        if (context.AutocorrectPresent)
            context.Compose(ModuleIds.Autocorrect, InitializeAutocorrect);
        else
            context.Skip(ModuleIds.Autocorrect, SkipNotPresent);

        if (context.AnytypePresent)
            context.Compose(ModuleIds.Anytype, StartAnytypeRuntime);
        else
            context.Skip(ModuleIds.Anytype, SkipNotPresent);
    }
}
