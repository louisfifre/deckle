using System.Diagnostics.Tracing;

namespace Deckle.Diagnostics;

public enum ObservationKind
{
    Operational,
    Dataset,
}

public static class ObservationTags
{
    public const EventTags Dataset = (EventTags)0x1;

    public const EventTags Milestone = (EventTags)0x2;

    public const EventTags Summary = (EventTags)0x4;

    public static ObservationKind GetKind(EventTags tags)
        => (tags & Dataset) != 0
            ? ObservationKind.Dataset
            : ObservationKind.Operational;

    public static bool IsMilestone(EventTags tags) => (tags & Milestone) != 0;

    public static bool IsSummary(EventTags tags) => (tags & Summary) != 0;
}
