using Deckle.Catalog;

namespace Deckle.Shell.TaskbarCover;

public partial class TaskbarCoverViewModel
{
    public IReadOnlyList<SettingDescriptor> SwitchManifest =>
    [
        Setting.Toggle(
            "TaskbarCoverPage_Group",
            () => Enabled,
            value => Enabled = value,
            defaultValue: () => new TaskbarCoverSettings().Enabled),
    ];

    public IReadOnlyList<SettingDescriptor> RevealManifest =>
    [
        Setting.Magnitude(
            "TaskbarCoverPage_ApproachCard",
            () => ApproachDistanceDip,
            value => ApproachDistanceDip = ApproachDistance.Clamp((int)Math.Round(value)),
            new MagnitudeArgs(
                ApproachDistance.MinimumDip,
                ReachMaximumDip(),
                Unit: ApproachDistance.UnitLabel,
                Integer: true,
                Preview: value => ApproachDistancePreviewed?.Invoke(ApproachDistance.Clamp((int)Math.Round(value)))),
            visibleWhen: () => Enabled,
            defaultValue: () => new TaskbarCoverSettings().ApproachDistanceDip),
    ];

    private static int ReachMaximumDip()
    {
        List<TaskbarPlacement> placements = TaskbarLocator.Locate();
        if (placements.Count == 0) return ApproachDistance.FallbackSliderMaximumDip;

        TaskbarPlacement p = placements[0];
        return ApproachDistance.SliderMaximum(
            CoverGeometry.MaxApproachDip(p.MonitorRect, p.Edge, p.DpiScale));
    }
}
