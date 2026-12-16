using System.Collections.Generic;
using Deckle.Catalog;

namespace Deckle.Input.Trackpad;

public partial class TrackpadViewModel
{
    public IReadOnlyList<SettingDescriptor> TrackpadEnabledSettingsManifest =>
    [
        Setting.Toggle("TrackpadPage_DragCard",
            () => Enabled,
            value => Enabled = value,
            defaultValue: () => new TrackpadSettings().Enabled),
    ];

    public IReadOnlyList<SettingDescriptor> TrackpadDragSettingsManifest =>
    [
        Setting.Magnitude("TrackpadPage_SpeedCard",
            () => DragSpeed,
            value => DragSpeed = value,
            new MagnitudeArgs(0.5, 2.0, Unit: "×"),
            defaultValue: () => new TrackpadSettings().DragSpeed),

        Setting.Magnitude("TrackpadPage_PressDelayCard",
            () => PressDelayMs,
            value => PressDelayMs = value,
            new MagnitudeArgs(TrackpadSettings.MinPressDelayMs, TrackpadSettings.MaxPressDelayMs,
                Unit: "ms", Integer: true),
            defaultValue: () => new TrackpadSettings().PressDelayMs),

        Setting.Magnitude("TrackpadPage_PressDistanceCard",
            () => PressDistancePx,
            value => PressDistancePx = value,
            new MagnitudeArgs(TrackpadSettings.MinPressDistancePx, TrackpadSettings.MaxPressDistancePx,
                Unit: "px", Integer: true),
            defaultValue: () => new TrackpadSettings().PressDistancePx),
    ];
}
