using Xunit;

namespace Deckle.Catalog.Tests;

[Trait("Category", "unit")]
public sealed class TimelineGeometryTests
{
    [Fact]
    public void WhatNoBlockCoversIsAGap()
    {
        Assert.Equal(
            [new TimelineBlock(0, 2), new TimelineBlock(6, 8), new TimelineBlock(9, 10)],
            TimelineGeometry.Gaps(10, [new(2, 4), new(4, 6), new(8, 9)]));
    }

    [Fact]
    public void ALaneFullOfBlocksHasNoGap() =>
        Assert.Empty(TimelineGeometry.Gaps(10, [new(0, 10)]));

    [Fact]
    public void ALabelIsCentredOnItsPointAndStaysInTheLane() =>
        Assert.Equal([0, 45, 90], TimelineGeometry.PlaceLabels([0, 50, 100], [10, 10, 10], 100, 5));

    [Fact]
    public void ALabelThatWouldCoverTheOneBeforeItIsLeftOut() =>
        Assert.Equal([10, null, 40], TimelineGeometry.PlaceLabels([15, 22, 45], [10, 10, 10], 100, 5));
}
