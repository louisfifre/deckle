using System.Collections.Generic;
using Deckle.Catalog;

namespace Deckle.Input.Trackpad;

public static class SettingsSearch
{
    public static IReadOnlyList<SettingSearchEntry> Entries { get; } =
    [
        new SettingSearchEntry
        {
            LabelKey = "TrackpadPage_DragCard",
            Keywords = ["gesture", "touchpad", "magic trackpad", "pickup", "drop"],
        },

        new SettingSearchEntry
        {
            LabelKey = "TrackpadPage_SpeedCard",
            Keywords = ["sensitivity", "acceleration", "velocity"],
        },
        new SettingSearchEntry
        {
            LabelKey = "TrackpadPage_PressDelayCard",
            Keywords = ["press", "click", "wait", "latency", "four-finger"],
        },
        new SettingSearchEntry
        {
            LabelKey = "TrackpadPage_PressDistanceCard",
            Keywords = ["press", "click", "movement", "threshold", "four-finger"],
        },

        new SettingSearchEntry
        {
            LabelKey = "TrackpadPage_GesturesCard",
            Keywords = ["swipe", "neutralize", "virtual desktop", "task view"],
        },
    ];
}
