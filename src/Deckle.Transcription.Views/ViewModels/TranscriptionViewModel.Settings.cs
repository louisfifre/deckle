using System;
using System.Collections.Generic;
using Deckle.Catalog;
using Deckle.Core;
using Deckle.Settings;
using Deckle.Localization;

namespace Deckle.Transcription.Views;

// ── TranscriptionViewModel — settings manifest ──────────────────────────────────────
//
// The declarative half of the module's surfaces (General, the Lexicon words section),
// kept beside the ViewModel that owns the values rather than in the page
// code-behind. Each entry declares one setting — its kind, its
// localization key (the x:Uid the hand-authored card carried, so the composer
// resolves the identical Header and Description from this module's .resw) and
// typed selectors onto this VM's own properties — and SettingsComposer turns
// each list into cards. No glyph on any card: the rail carries the module's
// icon, a card carries its words (2026-10-14).
//
// The restart footer stays hand-authored on TranscriptionPage.
//
// Single-source defaults on EVERY descriptor read the POCO initializer (new
// SpeechTrimSettings().<Field>) — the same literal SettingsService persists —
// so each card's reset goes active exactly when the value leaves that default.
public partial class TranscriptionViewModel
{
    // Dictation experience — the overlay HUD group, relocated from
    // GeneralPage. The overlay is a Group (master OverlayEnabled +
    // fade/position children, each masked while the master is off); the
    // position Choice matches the normalized "TopCenter"/"BottomCenter" the VM seeds.
    // Overlay animations are not set here: they follow the app-wide Animations
    // setting on the General page (Deckle.Hud.AnimationPreference, ADR-0009).
    // The transcript panel side Choice ("Left"/"Right") sits in the same group, since the
    // panel is part of the HUD and follows its master toggle.
    // Defaults read the shell POCO initializer (OverlaySettings), the
    // single source the shell's SettingsService persists. The x:Uids reuse the same
    // keys the General cards carried — already present in this module's .resw.
    public IReadOnlyList<SettingDescriptor> BehaviourSettings =>
    [
        Setting.Group("GeneralOverlayExpander",
            () => OverlayEnabled,
            value => OverlayEnabled = value,
            [
                Setting.Toggle("GeneralOverlayFadeCard",
                    () => OverlayFadeOnProximity,
                    value => OverlayFadeOnProximity = value,
                    defaultValue: () => new OverlaySettings().FadeOnProximity),
                Setting.Choice<string>("GeneralOverlayPositionCard",
                    () => OverlayPosition,
                    value => OverlayPosition = value,
                    [
                        ("TopCenter", "GeneralOverlayPositionTop"),
                        ("BottomCenter", "GeneralOverlayPositionBottom"),
                    ],
                    defaultValue: () => new OverlaySettings().Position),
                Setting.Choice<string>("GeneralTranscriptPanelSideCard",
                    () => TranscriptPanelSide,
                    value => TranscriptPanelSide = value,
                    [
                        ("Left", "GeneralTranscriptPanelSideLeft"),
                        ("Right", "GeneralTranscriptPanelSideRight"),
                    ],
                    defaultValue: () => new OverlaySettings().TranscriptPanelSide),
            ],
            defaultValue: () => new OverlaySettings().Enabled),
    ];

    // Maximum recording length — a group: the master switch "Limit recording
    // duration", off by default (the POCO's 0 = no limit), reveals one length in
    // minutes, a field with a slider (a length is swept by feel). The POCO and
    // the capture loop keep seconds; RecordingLimit and the two VM accessors do
    // the conversion. The child's default is the length the switch restores, so
    // the section reset returns the group to off. Hosted here, stored in the
    // capture settings (TranscriptionViewModel.RecordingLimit.cs).
    public IReadOnlyList<SettingDescriptor> RecordingLimitSettings =>
    [
        Setting.Group("RecordingLimitCard",
            () => LimitRecordingDuration,
            value => LimitRecordingDuration = value,
            [
                Setting.Magnitude("RecordingLimitDurationCard",
                    () => MaxRecordingDurationMinutes,
                    value => MaxRecordingDurationMinutes = value,
                    new MagnitudeArgs(Deckle.Audio.RecordingLimit.MinMinutes, Deckle.Audio.RecordingLimit.MaxMinutes,
                        Unit: "min", Integer: true),
                    defaultValue: () => Deckle.Audio.RecordingLimit.DefaultMinutes),
            ],
            defaultValue: () => Deckle.Audio.RecordingLimit.IsLimited(new Deckle.Audio.CaptureSettings().MaxRecordingDurationSeconds)),
    ];

    // GPU acceleration — the flat toggle under the "Speech engine" header. The
    // default reads the EngineSettings POCO initializer. UseGpu is
    // restart-coupled, but the RESTART FOOTER stays bespoke: it watches VM.UseGpu
    // directly, and the composer drives that same VM property, so a composed
    // toggle still trips the footer.
    public IReadOnlyList<SettingDescriptor> UseGpuSettingsManifest =>
    [
        Setting.Toggle("TranscriptionUseGpuCard",
            () => UseGpu,
            value => UseGpu = value,
            defaultValue: () => new EngineSettings().UseGpu),
    ];

    // Models folder — a standalone Path, so the composer renders it as the
    // folder fold ("Models folder" and its sentence in the header, the Location
    // line inside), with FolderPickerMode.Editable: a typeable field in the
    // path's place, for a path pasted from another machine. PathArgs
    // .DefaultPath carries the deferred AppPaths lookup (resolved once at compose
    // time). The default value is the TranscriptionSettings POCO initializer ("" =
    // fall back to AppPaths.ModelsDirectory), so the reset goes active exactly
    // when the user has repointed the folder.
    public IReadOnlyList<SettingDescriptor> ModelsDirectorySettingsManifest =>
    [
        Setting.Path("TranscriptionModelsDirCard",
            () => ModelsDirectory,
            value => ModelsDirectory = value,
            new PathArgs(FolderPickerMode.Editable, DefaultPath: () => AppPaths.ModelsDirectory, ShowValue: true),
            defaultValue: () => new TranscriptionSettings().ModelsDirectory),
    ];

    // The guard against text from silence and noise: the Silero parameters,
    // one fold with no master, alone in the Segmentation section at the foot of
    // Dictation > General (developer mode only), collapsed. Silero runs on
    // every recording whenever its model is ready (the streaming dictation,
    // the monolithic take, a file, a recovered take), and its threshold also
    // decides where a dictation is cut.
    public IReadOnlyList<SettingDescriptor> SilenceGuardSettings =>
    [
        Setting.Section("TranscriptionSilenceGuardsFold",
            [
                Setting.Magnitude("TranscriptionVadThresholdCard",
                    () => VadThreshold,
                    value => VadThreshold = value,
                    new MagnitudeArgs(0.1, 0.9),
                    defaultValue: () => new SpeechTrimSettings().Threshold),
                Setting.Magnitude("TranscriptionVadMinSilenceCard",
                    () => Seconds(VadMinSilenceDurationMs),
                    value => VadMinSilenceDurationMs = Milliseconds(value),
                    new MagnitudeArgs(0, 1, Unit: "s"),
                    defaultValue: () => Seconds(new SpeechTrimSettings().MinSilenceDurationMs)),
                // 0..0.4 s, not 0..0.2: the grain follows the span, and 0.01 s
                // is the one that writes the 0.03 s default exactly.
                Setting.Magnitude("TranscriptionVadSpeechPadCard",
                    () => Seconds(VadSpeechPadMs),
                    value => VadSpeechPadMs = Milliseconds(value),
                    new MagnitudeArgs(0, 0.4, Unit: "s"),
                    defaultValue: () => Seconds(new SpeechTrimSettings().SpeechPadMs)),
            ]),
    ];

    // Transcribe as you speak — the streaming pipeline. The switch is StreamingEnabled
    // (the user-facing on/off projected onto PipelineStrategyKind), a plain card
    // first in the "While you speak" section. It chooses the dictation pipeline
    // only: the cut lengths and the Segmentation section stay as they are while
    // streaming is off, since files and recovered takes are always cut and
    // trimmed with their values.
    //
    // The switch's default mirrors the VM's own projection of the segmenter Strategy
    // onto the bool (Load/Push: StreamingEnabled = Strategy == Streaming), read off a
    // fresh StreamingSettings so the shipped default Strategy (Streaming → true)
    // is the single source — no hand-copied bool.
    public IReadOnlyList<SettingDescriptor> StreamingSwitch =>
    [
        Setting.Toggle("TranscriptionStreamingEnabledCard",
            () => StreamingEnabled,
            value => StreamingEnabled = value,
            defaultValue: () => new StreamingSettings().Strategy == PipelineStrategyKind.Streaming),
    ];

    // The two lengths that cut a dictation, in "While you speak" after the
    // streaming switch, shown whatever it says: files and recovered takes are
    // cut with them too. 0.5..2 s grains at 0.05 s and 3..15 s at 0.5 s, so
    // both defaults (1 s, 5 s) land on a detent.
    public IReadOnlyList<SettingDescriptor> CutSettings =>
    [
        Setting.Magnitude("TranscriptionCutSilenceCard",
            () => Seconds(CutSilenceMs),
            value => CutSilenceMs = Milliseconds(value),
            new MagnitudeArgs(Seconds(SegmenterSettings.MinCutSilenceMs), Seconds(SegmenterSettings.MaxCutSilenceMs), Unit: "s"),
            defaultValue: () => Seconds(new SegmenterSettings().CutSilenceMs)),
        Setting.Magnitude("TranscriptionParagraphPauseCard",
            () => Seconds(ParagraphPauseMs),
            value => ParagraphPauseMs = Milliseconds(value),
            new MagnitudeArgs(Seconds(SegmenterSettings.MinParagraphPauseMs), Seconds(SegmenterSettings.MaxParagraphPauseMs), Unit: "s"),
            defaultValue: () => Seconds(new SegmenterSettings().ParagraphPauseMs)),
    ];

    // The durations are stored and held in milliseconds (the settings file, the
    // POCOs and the view model keep their unit, so a saved file loads unchanged)
    // and shown in seconds: the manifest converts at the selector, the one place
    // the unit changes. The milliseconds are rounded back to whole ones, so a
    // field value of 0.03 s lands on 30, never 29.999.
    private static double Seconds(double milliseconds) => milliseconds / 1000.0;
    private static double Milliseconds(double seconds) => Math.Round(seconds * 1000.0);
}
