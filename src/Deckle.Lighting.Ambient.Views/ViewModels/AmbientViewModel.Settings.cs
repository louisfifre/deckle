using Deckle.Catalog;

namespace Deckle.Lighting.Ambient.Views;

public partial class AmbientViewModel
{
    public IReadOnlyList<SettingDescriptor> StateSettings =>
    [
        Setting.Toggle(
            "AmbientEnabledCard",
            () => Enabled,
            value => Enabled = value,
            defaultValue: () => new AmbientSettings().Enabled),
    ];

    public IReadOnlyList<SettingDescriptor> BehaviourSettings =>
    [
        Setting.Section(
            "AmbientZonesGroup",
            [
                Setting.Choice<BorderThicknessMode>(
                    "AmbientBorderModeCard",
                    () => BorderMode,
                    value => BorderMode = value,
                    [
                        (BorderThicknessMode.Share, "AmbientBorderModeShare"),
                        (BorderThicknessMode.Cells, "AmbientBorderModeCells"),
                    ],
                    defaultValue: () => new AmbientSettings().BorderMode),
                Setting.Magnitude(
                    "AmbientBorderDepthCard",
                    () => BorderDepthPercent,
                    value => BorderDepthPercent = value,
                    new MagnitudeArgs(5, 50, Unit: "%"),
                    visibleWhen: () => BorderMode == BorderThicknessMode.Share,
                    defaultValue: () => new AmbientSettings().BorderDepth * 100.0),
                Setting.Magnitude(
                    "AmbientBorderCellsCard",
                    () => BorderCells,
                    value => BorderCells = (int)Math.Round(value),
                    new MagnitudeArgs(4, 24, Integer: true),
                    visibleWhen: () => BorderMode == BorderThicknessMode.Cells,
                    defaultValue: () => new AmbientSettings().BorderCells),
            ]),
    ];

    public IReadOnlyList<SettingDescriptor> TuningSettings =>
    [
        Setting.Curve(
            "AmbientBrightnessCurveCard",
            () => new CurvePoints(BrightnessCurveX1, BrightnessCurveY1, BrightnessCurveX2, BrightnessCurveY2),
            p =>
            {
                BrightnessCurveX1 = p.X1; BrightnessCurveY1 = p.Y1;
                BrightnessCurveX2 = p.X2; BrightnessCurveY2 = p.Y2;
            },
            new CurveArgs(
                Frame: () => new CurveFrame(0, 0, 100, 100, 100, 100, Axes: true, XUnit: "%", YUnit: "%"),
                Floor: () => MinBrightnessEnabled ? MinBrightness / HueMaxBrightness * 100.0 : null),
            defaultValue: () =>
            {
                var d = new AmbientSettings();
                return new CurvePoints(d.BrightnessCurveX1, d.BrightnessCurveY1, d.BrightnessCurveX2, d.BrightnessCurveY2);
            }),
        Setting.Group(
            "AmbientMinBrightnessGroup",
            () => MinBrightnessEnabled,
            value => MinBrightnessEnabled = value,
            [
                Setting.Magnitude(
                    "AmbientMinBrightnessCard",
                    () => MinBrightnessToPercent(MinBrightness),
                    value => MinBrightness = PercentToMinBrightness(value),
                    new MagnitudeArgs(0, 100, Unit: "%", Integer: true),
                    defaultValue: () => MinBrightnessToPercent(new AmbientSettings().MinBrightness)),
            ],
            defaultValue: () => new AmbientSettings().MinBrightnessEnabled),
        Setting.Magnitude(
            "AmbientSmoothingCard",
            () => SmoothingAlpha,
            value => SmoothingAlpha = value,
            new MagnitudeArgs(0.05, 1),
            defaultValue: () => new AmbientSettings().SmoothingAlpha),
        Setting.Magnitude(
            "AmbientChangeThresholdCard",
            () => ChangeThreshold,
            value => ChangeThreshold = (int)Math.Round(value),
            new MagnitudeArgs(0, 30, Integer: true),
            defaultValue: () => new AmbientSettings().ChangeThreshold),
        Setting.Magnitude(
            "AmbientExposureCard",
            () => ExposureEv,
            value => ExposureEv = value,
            new MagnitudeArgs(-2, 2, Unit: "EV"),
            defaultValue: () => new AmbientSettings().ExposureEv),
        Setting.Magnitude(
            "AmbientSaturationCard",
            () => SaturationBoost,
            value => SaturationBoost = value,
            new MagnitudeArgs(0, 2, Unit: "×"),
            defaultValue: () => new AmbientSettings().SaturationBoost),
    ];

    private const double HueMaxBrightness = 254.0;

    private static int MinBrightnessToPercent(int hue) =>
        (int)Math.Round(hue / HueMaxBrightness * 100.0);

    private static int PercentToMinBrightness(double percent) =>
        (int)Math.Round(percent / 100.0 * HueMaxBrightness);
}
