namespace Deckle.Browser;

public enum HistoryDayKind
{
    Today,
    Yesterday,
    Date,
}

public sealed record HistoryGroup(DateOnly Day, HistoryDayKind Kind, IReadOnlyList<HistoryEntry> Entries);

public static class HistoryGroups
{
    public static DateOnly DayOf(DateTimeOffset at, TimeZoneInfo zone) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(at, zone).DateTime);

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
