using Xunit;

namespace Deckle.Audio.Tests;

// The last seconds the voice meter keeps for the microphone test's playback
// and verdict.
[Trait("Category", "unit")]
public class RecentAudioTests
{
    [Fact]
    public void BelowItsCapacityItKeepsEverythingInOrder()
    {
        var recent = new RecentAudio(5);

        recent.Append([1f, 2f]);
        recent.Append([3f]);

        Assert.Equal(new[] { 1f, 2f, 3f }, recent.ToArray());
    }

    [Fact]
    public void PastItsCapacityTheOldestSamplesFallOff()
    {
        var recent = new RecentAudio(4);

        recent.Append([1f, 2f, 3f]);
        recent.Append([4f, 5f, 6f]);

        Assert.Equal(new[] { 3f, 4f, 5f, 6f }, recent.ToArray());
    }

    [Fact]
    public void AnAppendLongerThanTheCapacityKeepsItsEnd()
    {
        var recent = new RecentAudio(3);

        recent.Append([1f, 2f, 3f, 4f, 5f]);

        Assert.Equal(new[] { 3f, 4f, 5f }, recent.ToArray());
    }

    [Fact]
    public void ClearStartsANewTake()
    {
        var recent = new RecentAudio(3);
        recent.Append([1f, 2f]);

        recent.Clear();
        recent.Append([7f]);

        Assert.Equal(new[] { 7f }, recent.ToArray());
    }
}
