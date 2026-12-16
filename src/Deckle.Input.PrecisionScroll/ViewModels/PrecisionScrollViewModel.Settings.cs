using Deckle.Catalog;

namespace Deckle.Input.PrecisionScroll;

public partial class PrecisionScrollViewModel
{
    public IReadOnlyList<SettingDescriptor> SwitchManifest =>
    [
        Setting.Toggle(
            "PrecisionScrollPage_Group",
            () => Enabled,
            value => Enabled = value,
            defaultValue: () => new PrecisionScrollSettings().Enabled),
    ];

    public IReadOnlyList<SettingDescriptor> ScrollingManifest =>
    [
        Setting.Magnitude(
            "PrecisionScrollPage_DistancePerDetentCard",
            () => DistancePerDetentMm,
            value => DistancePerDetentMm = value,
            new MagnitudeArgs(
                PrecisionScrollTuning.DistancePerDetentMinimum,
                PrecisionScrollTuning.DistancePerDetentMaximum,
                Unit: "mm/step"),
            defaultValue: () => new PrecisionScrollTuning().DistancePerDetentMm),
    ];
}
