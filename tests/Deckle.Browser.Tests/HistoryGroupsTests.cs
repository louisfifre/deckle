using Xunit;

namespace Deckle.Browser.Tests;

[Trait("Category", "unit")]
public sealed class HistoryGroupsTests
{
    // A zone with a fixed offset away from UTC, so a local day is not the UTC day.
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.CreateCustomTimeZone("test+5", TimeSpan.FromHours(5), "test", "test");

    private static HistoryEntry Entry(string url, DateTimeOffset at) => new(url, url, at, 1);

    private static DateTimeOffset LocalNoon(DateOnly day) =>
        new(day.ToDateTime(new TimeOnly(12, 0)), TimeSpan.FromHours(5));

    [Fact]
    public void EntriesComeNewestFirstAcrossDaysWithTodayThenYesterdayThenDates()
    {
        DateTimeOffset now = LocalNoon(new DateOnly(2026, 6, 10));
        HistoryEntry old = Entry("https://old.test/", now.AddDays(-5));
        HistoryEntry yesterday = Entry("https://yesterday.test/", now.AddDays(-1));
        HistoryEntry morning = Entry("https://morning.test/", now.AddHours(-3));
        HistoryEntry recent = Entry("https://recent.test/", now.AddMinutes(-1));

        IReadOnlyList<HistoryGroup> groups = HistoryGroups.Group([old, morning, yesterday, recent], now, Zone);

        Assert.Equal([HistoryDayKind.Today, HistoryDayKind.Yesterday, HistoryDayKind.Date], groups.Select(g => g.Kind));
        Assert.Equal([recent, morning], groups[0].Entries);
        Assert.Equal([yesterday], groups[1].Entries);
        Assert.Equal([old], groups[2].Entries);
        Assert.Equal(HistoryGroups.DayOf(old.LastVisit, Zone), groups[2].Day);
    }

    [Fact]
    public void TheDayBoundaryIsTheLocalMidnightNotTheUtcOne()
    {
        DateOnly day = new(2026, 6, 10);
        DateTimeOffset midnight = new(day.ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(5));
        DateTimeOffset now = midnight.AddHours(12);
        HistoryEntry justAfter = Entry("https://after.test/", midnight);
        HistoryEntry justBefore = Entry("https://before.test/", midnight.AddTicks(-1));

        // At the local midnight the UTC date is still the day before: the zone decides.
        Assert.Equal(day, HistoryGroups.DayOf(justAfter.LastVisit, Zone));
        Assert.Equal(day.AddDays(-1), HistoryGroups.DayOf(justBefore.LastVisit, Zone));

        IReadOnlyList<HistoryGroup> groups = HistoryGroups.Group([justBefore, justAfter], now, Zone);

        Assert.Equal([HistoryDayKind.Today, HistoryDayKind.Yesterday], groups.Select(g => g.Kind));
        Assert.Equal([justAfter], groups[0].Entries);
        Assert.Equal([justBefore], groups[1].Entries);
    }

    [Fact]
    public void NoEntryGivesNoGroup() =>
        Assert.Empty(HistoryGroups.Group([], DateTimeOffset.UtcNow, Zone));
}
