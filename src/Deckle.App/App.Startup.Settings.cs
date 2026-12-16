using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Diagnostics.Logging;
using Deckle.Diagnostics.Telemetry;
using Deckle.Hud;
using Deckle.Lighting.Ambient;
using Deckle.Modules;
using Deckle.Setup;
using Deckle.Shell;
using Deckle.Shell.TaskbarCover;
using Deckle.Shell.TrayMenu;
using Deckle.Transcription;
using Deckle.Localization;

namespace Deckle.App;

public partial class App
{
    private void WireStartupSettings(StartupContext context)
    {
        WireSettingsSurface(context);
        StartUpdateChecks();
        OfferOwnAnimations();
    }

    private void WireSettingsSurface(StartupContext context)
    {
        Deckle.Hud.HudChrono.MaxRecordingDurationSecondsProvider =
            () => Audio.CaptureSettingsService.Instance.Current.MaxRecordingDurationSeconds;

        Settings.SettingsHost.ApplyTheme       = ApplyTheme;
        Settings.SettingsHost.RestartApp       = RestartApp;
        Settings.SettingsHost.GetSettingsWindow = () => _settingsWindow;
        Catalog.SettingsNavigation.GoToPage = tag => _settingsWindow?.SelectPage(tag);
        Catalog.SettingsNavigation.OpenSubpage = (page, parameter) => _settingsWindow?.OpenSubpage(page, parameter);
        Catalog.SettingsComposer.PathControlFactory = args =>
            new Settings.FolderLocationLine(args.Mode, args.DefaultPath?.Invoke() ?? string.Empty);
        Settings.TelemetryConsentWiring.Wire();
        Settings.SettingsHost.OpenSetupWizard  = async () =>
        {
            var setup = new Deckle.Setup.SetupWindow();
            setup.Body.Navigate(typeof(Deckle.Setup.ModulesPage), setup);
            setup.Activate();

            bool ok = await setup.Completion;
            if (ok)
                RestartApp(ModulePresence.IsPresent(ModuleIds.Transcription)
                    ? Transcription.Views.TranscriptionSettingsModule.PageTag
                    : null);
        };

        Settings.SettingsHost.IsSpeechProvisioned = ParakeetModelPresent;

        Settings.SettingsHost.InspectParakeetModelFolder = configured =>
        {
            string modelsDirectory = TranscriptionSettingsService.Instance.ResolveModelsDirectory();
            var files = Deckle.Transcription.Parakeet.ParakeetModelFiles.Resolve(configured, modelsDirectory);
            return new Settings.ParakeetModelFolderState(
                files.Directory,
                Deckle.Transcription.Parakeet.ParakeetModelCatalog.IsPresent(
                    configured, modelsDirectory, TranscriptionSettingsService.Instance.Current.Engine.ParakeetEncoder),
                files.HasFp16Encoder);
        };

        WireUpdaterHooks();

        Settings.SettingsHost.RelocateDataRoot = StartDataRelocation;

        Settings.SettingsHost.IsHotkeyActionAvailable =
            id => _hotkeyActions.Any(action => action.ToggleId == id);

        Settings.SettingsHost.ProfileHotkeys = () => _profileHotkeyActions
            .Select(action => action.Chord() is { } chord
                ? new Settings.ProfileHotkey(action.Label, chord)
                : null)
            .OfType<Settings.ProfileHotkey>()
            .ToList();

        Settings.SettingsHost.CaptureInterface = InterfaceCapture.FromSettingsAsync;

        void RegisterSettingsModule(
            Catalog.SettingsModuleDescriptor page,
            System.Collections.Generic.IReadOnlyList<Catalog.SettingSearchEntry> entries)
        {
            Settings.SettingsModuleRegistry.Register(page);
            Settings.SettingsSearchIndex.Register(page, entries);
        }

        var diagnostics = Diagnostics.Logging.Views.DiagnosticsSettingsModule.Describe(order: 600);

        void ContributeDiagnostics(
            Catalog.DiagnosticsContribution contribution,
            string owningAssembly,
            System.Collections.Generic.IReadOnlyList<Catalog.SettingSearchEntry> entries)
        {
            Catalog.DiagnosticsRegistry.Register(contribution);
            Settings.SettingsSearchIndex.RegisterPage(
                diagnostics.PageTag,
                owningAssembly,
                diagnostics.Glyph,
                Deckle.Localization.Loc.GetFrom(diagnostics.OwningAssembly, diagnostics.LabelKey),
                entries);
        }

        Catalog.SettingsModuleDescriptor lexicon = LexiconSettingsPage.Describe();

        void ContributeLexicon(
            System.Collections.Generic.IReadOnlyList<Catalog.LexiconContribution> sections,
            string owningAssembly,
            System.Collections.Generic.IReadOnlyList<Catalog.SettingSearchEntry> entries)
        {
            foreach (Catalog.LexiconContribution section in sections)
                Catalog.LexiconRegistry.Register(section);
            Settings.SettingsSearchIndex.RegisterPage(
                lexicon.PageTag,
                owningAssembly,
                lexicon.Glyph,
                Deckle.Localization.Loc.GetFrom(lexicon.OwningAssembly, lexicon.LabelKey),
                entries);
        }

        LexiconSettingsPage.Register(
            context.TranscriptionPresent,
            context.AutocorrectPresent,
            RegisterSettingsModule,
            ContributeLexicon);

        if (context.TranscriptionPresent)
        {
            DictationSettingsPages.Register(RegisterSettingsModule);
            ContributeDiagnostics(
                Transcription.Views.TranscriptionTelemetryViewModel.Contribution(order: 100),
                "Deckle.Transcription.Views",
                Transcription.Views.SettingsSearch.TelemetryEntries);
        }

        if (context.RewritePresent)
        {
            bool transcriptionPresent = context.TranscriptionPresent;
            Llm.Rewrite.Views.LlmSettingsModule.TranscriptionStreams = () =>
                transcriptionPresent
                && TranscriptionSettingsService.Instance.Current.Streaming.Strategy == PipelineStrategyKind.Streaming;
            bool autocorrectPresent = context.AutocorrectPresent;
            Llm.Rewrite.Views.LlmSettingsModule.ParagraphCorrectionOn = () =>
                autocorrectPresent
                && Autocorrect.AutocorrectSettingsService.Instance.Current is { Enabled: true, ParagraphCorrection: true };
            if (autocorrectPresent)
                Llm.Rewrite.Views.LlmSettingsModule.TypedTextRewrite = new(
                    () => Autocorrect.AutocorrectSettingsService.Instance.Current.ParagraphCorrection,
                    Autocorrect.AutocorrectSettingsService.Instance.SetParagraphCorrection);
            RegisterSettingsModule(Llm.Rewrite.Views.LlmSettingsModule.Describe(order: 200), Llm.Rewrite.Views.SettingsSearch.Entries);
        }
        if (context.AutocorrectPresent)
        {
            Autocorrect.Views.AutocorrectSettingsModule.ParagraphCorrectionPresent = context.RewritePresent;
            if (context.RewritePresent)
            {
                Autocorrect.Views.AutocorrectSettingsModule.ParagraphCorrectionSetup = () =>
                    Llm.Rewrite.ParagraphRewriteAvailabilityMonitor.Instance.Current switch
                    {
                        Llm.Rewrite.ParagraphRewriteAvailability.OllamaUnreachable => Autocorrect.Views.ParagraphCorrectionSetup.OllamaNotRunning,
                        Llm.Rewrite.ParagraphRewriteAvailability.ModelMissing      => Autocorrect.Views.ParagraphCorrectionSetup.ModelMissing,
                        Llm.Rewrite.ParagraphRewriteAvailability.ProviderOff       => Autocorrect.Views.ParagraphCorrectionSetup.ProviderOff,
                        _                                                          => Autocorrect.Views.ParagraphCorrectionSetup.None,
                    };
                Autocorrect.Views.AutocorrectSettingsModule.ParagraphCorrectionModel = Llm.Rewrite.ParagraphRewrite.Model;
                Autocorrect.Views.AutocorrectSettingsModule.ParagraphCorrectionSetupPageTag =
                    Llm.Rewrite.Views.LlmSettingsModule.PageTag;
                Llm.Rewrite.ParagraphRewriteAvailabilityMonitor.Instance.Changed +=
                    Autocorrect.Views.AutocorrectSettingsModule.RaiseParagraphCorrectionSetupChanged;
            }
            RegisterSettingsModule(
                Autocorrect.Views.AutocorrectSettingsModule.Describe(order: 300),
                Autocorrect.Views.SettingsSearch.Entries);
            RegisterSettingsModule(
                Autocorrect.Views.AutocorrectSettingsModule.DescribeAppsEnrolled(order: 320),
                Autocorrect.Views.SettingsSearch.AppsEnrolledEntries);
        }
        if (context.AmbientPresent)
            RegisterSettingsModule(Lighting.Ambient.Views.AmbientSettingsModule.Describe(order: 400), Lighting.Ambient.Views.SettingsSearch.Entries);
        if (context.TrackpadPresent)
            RegisterSettingsModule(Input.Trackpad.TrackpadSettingsModule.Describe(order: 500), Input.Trackpad.SettingsSearch.Entries);
        if (context.PrecisionScrollPresent)
            RegisterSettingsModule(Input.PrecisionScroll.PrecisionScrollSettingsModule.Describe(order: 550), Input.PrecisionScroll.SettingsSearch.Entries);
        if (context.OrchestrationPresent)
            RegisterSettingsModule(Orchestration.OrchestrationSettingsModule.Describe(order: 560), Orchestration.SettingsSearch.Entries);
        RegisterSettingsModule(Shell.Taskbar.TaskbarSettingsModule.Describe(order: 580), Shell.Taskbar.SettingsSearch.Entries);
        RegisterSettingsModule(Shell.TaskbarCover.TaskbarCoverSettingsModule.Describe(order: 581), Shell.TaskbarCover.SettingsSearch.Entries);
        RegisterSettingsModule(diagnostics, Diagnostics.Logging.Views.SettingsSearch.Entries);

        Settings.SettingsSearchIndex.RegisterPage(
            "Deckle.Settings.GeneralPage",
            "Deckle.Settings",
            Deckle.Catalog.Glyphs.Settings,
            Deckle.Localization.Loc.GetFrom("Deckle.Settings", "SettingsNavGeneral/Content"),
            Settings.SettingsSearch.Entries);
        Settings.SettingsSearchIndex.RegisterPage(
            "Deckle.Settings.HotkeysPage",
            "Deckle.Settings",
            Deckle.Catalog.Glyphs.Shortcut,
            Deckle.Localization.Loc.GetFrom("Deckle.Settings", "SettingsNavHotkeys/Content"),
            Settings.SettingsSearch.HotkeyEntries);
    }
}

