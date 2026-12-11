using System;
using System.Collections.Generic;
using Deckle.Catalog;
using Deckle.Core;
using Deckle.Settings;
using Deckle.Localization;

namespace Deckle.Transcription.Views;

public partial class TranscriptionViewModel
{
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

    public IReadOnlyList<SettingDescriptor> UseGpuSettingsManifest =>
    [
        Setting.Toggle("TranscriptionUseGpuCard",
            () => UseGpu,
            value => UseGpu = value,
            defaultValue: () => new EngineSettings().UseGpu),
    ];

    public IReadOnlyList<SettingDescriptor> ModelsDirectorySettingsManifest =>
    [
        Setting.Path("TranscriptionModelsDirCard",
            () => ModelsDirectory,
            value => ModelsDirectory = value,
            new PathArgs(FolderPickerMode.Editable, DefaultPath: () => AppPaths.ModelsDirectory, ShowValue: true),
            defaultValue: () => new TranscriptionSettings().ModelsDirectory),
    ];

    public IReadOnlyList<SettingDescriptor> SilenceGuardSettings =>
    [
        Setting.Section("TranscriptionSilenceGuardsFold",
            [
                Setting.Toggle("TranscriptionVadEnabledCard",
                    () => VadEnabled,
                    value => VadEnabled = value,
                    defaultValue: () => new SpeechTrimSettings().Enabled),
                Setting.Magnitude("TranscriptionVadThresholdCard",
                    () => VadThreshold,
                    value => VadThreshold = value,
                    new MagnitudeArgs(0.1, 0.9),
                    visibleWhen: () => VadEnabled,
                    defaultValue: () => new SpeechTrimSettings().Threshold),
                Setting.Magnitude("TranscriptionVadMinSilenceCard",
                    () => Seconds(VadMinSilenceDurationMs),
                    value => VadMinSilenceDurationMs = Milliseconds(value),
                    new MagnitudeArgs(0, 1, Unit: "s"),
                    visibleWhen: () => VadEnabled,
                    defaultValue: () => Seconds(new SpeechTrimSettings().MinSilenceDurationMs)),
                Setting.Magnitude("TranscriptionVadSpeechPadCard",
                    () => Seconds(VadSpeechPadMs),
                    value => VadSpeechPadMs = Milliseconds(value),
                    new MagnitudeArgs(0, 0.4, Unit: "s"),
                    visibleWhen: () => VadEnabled,
                    defaultValue: () => Seconds(new SpeechTrimSettings().SpeechPadMs)),
            ]),
    ];

    public IReadOnlyList<SettingDescriptor> StreamingSwitch =>
    [
        Setting.Toggle("TranscriptionStreamingEnabledCard",
            () => StreamingEnabled,
            value => StreamingEnabled = value,
            defaultValue: () => new StreamingSettings().Strategy == PipelineStrategyKind.Streaming),
    ];

    public IReadOnlyList<SettingDescriptor> SegmentationSettings =>
    [
        Setting.Curve("TranscriptionCutCurveCard",
            () => new CurvePoints(SegCurveX1, SegCurveY1, SegCurveX2, SegCurveY2),
            p => { SegCurveX1 = p.X1; SegCurveY1 = p.Y1; SegCurveX2 = p.X2; SegCurveY2 = p.Y2; },
            new CurveArgs(
                Frame: CutCurveFrame,
                Describe: _ => CutCurveSentence(),
                Anchors:
                [
                    new CurveAnchor("TranscriptionSegHangoverMaxCard",
                        () => Seconds(SegHangoverMaxMs), value => SegHangoverMaxMs = Milliseconds(value),
                        0.5, 15,
                        Default: () => Seconds(new EnergySegmenterSettings().HangoverMaxMs),
                        Role: CurveAnchorRole.OriginY),
                    new CurveAnchor("TranscriptionSegHangoverMinCard",
                        () => Seconds(SegHangoverMinMs), value => SegHangoverMinMs = Milliseconds(value),
                        0.1, 2,
                        Default: () => Seconds(new EnergySegmenterSettings().HangoverMinMs),
                        Role: CurveAnchorRole.EndY),
                    new CurveAnchor("TranscriptionSegHangoverRampStartCard",
                        () => Seconds(SegHangoverRampStartMs), value => SegHangoverRampStartMs = Milliseconds(value),
                        0, 200, Integer: true,
                        Default: () => Seconds(new EnergySegmenterSettings().HangoverRampStartMs),
                        Role: CurveAnchorRole.OriginX),
                    new CurveAnchor("TranscriptionSegHangoverRampEndCard",
                        () => Seconds(SegHangoverRampEndMs), value => SegHangoverRampEndMs = Milliseconds(value),
                        30, 230, Integer: true,
                        Default: () => Seconds(new EnergySegmenterSettings().HangoverRampEndMs),
                        Role: CurveAnchorRole.EndX),
                ],
                Pause: new PauseStripArgs("TranscriptionCutPauseStrip",
                    MinimumSpeech: new CurveAnchor("TranscriptionMinSpeechCard",
                        () => Seconds(MinSpeechMs), value => MinSpeechMs = Milliseconds(value),
                        0, 1,
                        Default: () => Seconds(new StreamingSettings().MinSpeechMs)),
                    Margin: new CurveAnchor("TranscriptionSegMarginCard",
                        () => Seconds(SegMarginMs), value => SegMarginMs = Milliseconds(value),
                        0, 1,
                        Default: () => Seconds(new EnergySegmenterSettings().MarginMs)),
                    CutAfter: () => Seconds(SegHangoverMinMs))),
            defaultValue: () =>
            {
                var d = new EnergySegmenterSettings();
                return new CurvePoints(d.HangoverCurveX1, d.HangoverCurveY1, d.HangoverCurveX2, d.HangoverCurveY2);
            }),
    ];

    private static double Seconds(double milliseconds) => milliseconds / 1000.0;
    private static double Milliseconds(double seconds) => Math.Round(seconds * 1000.0);

    private CurveFrame CutCurveFrame()
    {
        double max = Math.Max(SegHangoverMaxMs / 1000.0, 1e-3);
        double min = Math.Min(SegHangoverMinMs / 1000.0, max);
        double start = Math.Max(0, SegHangoverRampStartMs / 1000.0);
        double end = Math.Max(start, SegHangoverRampEndMs / 1000.0);
        double xMax = end + Math.Max((end - start) * 0.15, 5.0);
        double yMax = max * 1.25;
        return new CurveFrame(start, max, end, min, xMax, yMax, Axes: true, XUnit: "s", YUnit: "s");
    }

    private string? CutCurveSentence()
    {
        string? format = Loc.GetFromOptional("Deckle.Transcription.Views", "TranscriptionCutCurveSentence_Format");
        if (format is null) return null;
        double start = SegHangoverRampStartMs / 1000.0;
        double end = Math.Max(start, SegHangoverRampEndMs / 1000.0);
        return string.Format(System.Globalization.CultureInfo.CurrentCulture, format,
            SegHangoverMaxMs / 1000.0, start, SegHangoverMinMs / 1000.0, end);
    }
}
