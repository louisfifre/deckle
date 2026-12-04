namespace Deckle.Browser;

/// <summary>Which heading a day of the history takes: the day of the call, the day before it, or its date.</summary>
public enum HistoryDayKind
{
    Today,
    Yesterday,
    Date,
}

/// <summary>The pages visited on one local calendar day, the most recent first.</summary>
public sealed record HistoryGroup(DateOnly Day, HistoryDayKind Kind, IReadOnlyList<HistoryEntry> Entries);

// The history as the view shows it: newest first, grouped by local calendar
// day. Pure: the clock and the zone are arguments, so the day boundary is the
// one DayOf draws, in any zone.
public static class HistoryGroups
{
    /// <summary>The local calendar day an instant falls on in the zone: the boundary between two groups.</summary>
    public static DateOnly DayOf(DateTimeOffset at, TimeZoneInfo zone) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(at, zone).DateTime);

    /// <summary>The entries ordered newest first and cut at each local midnight; days newest first.</summary>
    public static IReadOnlyList<HistoryGroup> Group(IEnumerable<HistoryEntry> entries, DateTimeOffset now, TimeZoneInfo zone)
    {
        DateOnly today = DayOf(now, zone);
        return
        [
            .. entries
                .OrderByDescending(e => e.LastVisit)
                .GroupBy(e => DayOf(e.LastVisit, zone))
                .OrderByDescending(g => g.Key)
                .Select(g => new HistoryGroup(
                    g.Key,
                    g.Key == today ? HistoryDayKind.Today : g.Key == today.AddDays(-1) ? HistoryDayKind.Yesterday : HistoryDayKind.Date,
                    [.. g])),
        ];
    }
}
