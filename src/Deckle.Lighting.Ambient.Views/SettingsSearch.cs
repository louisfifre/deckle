using System.Collections.Generic;
using Deckle.Catalog;
using Deckle.Localization;

namespace Deckle.Lighting.Ambient.Views;

public static class SettingsSearch
{
    public static IReadOnlyList<SettingSearchEntry> Entries { get; } =
    [
        new() { LabelKey = "AmbientEnabledCard", Keywords = ["ambilight", "bias lighting", "backlight"] },
        new() { LabelKey = "AmbientZonesGroup", Keywords = ["zones", "edges", "border", "depth", "band"] },
        new() { LabelKey = "AmbientLightsExpander", Keywords = ["per light", "lamp", "identify", "zone", "placement"] },
        new() { LabelKey = "AmbientBrightnessCurveCard", Keywords = ["curve", "bezier", "response", "shadows"] },
        new() { LabelKey = "AmbientMinBrightnessGroup", Keywords = ["minimum brightness", "floor", "dark scenes"] },
        new() { LabelKey = "AmbientSmoothingCard", Keywords = ["smoothing", "speed", "fade", "lag"] },
        new() { LabelKey = "AmbientChangeThresholdCard", Keywords = ["threshold", "steps", "flicker", "steady"] },
        new() { LabelKey = "AmbientExposureCard", Keywords = ["ev", "brightness", "hdr"] },
        new() { LabelKey = "AmbientSaturationCard", Keywords = ["vivid", "colour", "color", "chroma"] },
        new() { LabelKey = "AmbientMonitorCard", Keywords = ["monitor", "screen", "display"] },
        new() { LabelKey = "HueBridgeExpander", Keywords = ["philips", "pair", "connect"] },
        new() { LabelKey = "HueBridgeAddressCard", Keywords = ["ip", "discover", "network"] },
        new() { LabelKey = "HueBridgeGroupCard", Keywords = ["area", "entertainment", "lights", "room"] },
        new() { LabelKey = "HueBridgeForgetCard", Keywords = ["remove", "unpair", "delete"] },
    ];
}
