using Deckle.Catalog;
using Xunit;

namespace Deckle.Catalog.Tests;

[Trait("Category", "unit")]
public class GestureHoldTests
{
    [Fact]
    public void AValueOfferedOutsideAGestureIsWrittenAtOnce()
    {
        var hold = new GestureHold();

        Assert.True(hold.Offer(3));
        Assert.Null(hold.End());
    }

    [Fact]
    public void ValuesOfferedDuringAGestureAreHeldAndTheLastOneComesOutAtTheRelease()
    {
        var hold = new GestureHold();
        hold.Begin();

        Assert.False(hold.Offer(1));
        Assert.False(hold.Offer(2));
        Assert.False(hold.Offer(3));

        Assert.Equal(3, hold.End());
    }

    [Fact]
    public void AGestureThatCrossedNoDetentWritesNothing()
    {
        var hold = new GestureHold();
        hold.Begin();

        Assert.Null(hold.End());
    }

    [Fact]
    public void EndingTwiceWritesTheHeldValueOnlyOnce()
    {
        var hold = new GestureHold();
        hold.Begin();
        hold.Offer(7);

        Assert.Equal(7, hold.End());
        Assert.Null(hold.End());
    }

    [Fact]
    public void ANewPressDropsWhatAnEarlierGestureLeftBehind()
    {
        var hold = new GestureHold();
        hold.Begin();
        hold.Offer(1);
        hold.Begin();

        Assert.Null(hold.End());
    }

    [Fact]
    public void AfterTheReleaseValuesAreWrittenAtOnceAgain()
    {
        var hold = new GestureHold();
        hold.Begin();
        hold.Offer(1);
        hold.End();

        Assert.True(hold.Offer(5));
    }
}
