using Xunit;

namespace Deckle.Browser.Tests;

// D8.6, "the lists refresh at most every 24 hours": the product's interval
// (FilterLists.MaxAge, four days) is not shorter than 24 hours, and a list
// written less than 24 hours ago is never stale.
[Trait("Category", "unit")]
public sealed class FilterRefreshIntervalTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void TheIntervalIsNotShorterThan24Hours() => Assert.True(FilterLists.MaxAge >= TimeSpan.FromHours(24));

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(12)]
    [InlineData(23)]
    public void AListWrittenLessThan24HoursAgoIsNotFetchedAgain(int hoursAgo) =>
        Assert.False(FilterLists.IsStale(Now.AddHours(-hoursAgo), Now));
}
