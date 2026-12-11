using Deckle.Audio;
using Xunit;

namespace Deckle.Transcription.Views.Tests;

[Trait("Category", "unit")]
public class RecordingLimitTests
{
    [Fact]
    public void StoredZeroIsOffAndShowsTheDefaultLength()
    {
        var vm = new TranscriptionViewModel { MaxRecordingDurationSeconds = 0 };

        Assert.False(vm.LimitRecordingDuration);
        Assert.Equal(RecordingLimit.DefaultMinutes, vm.MaxRecordingDurationMinutes);
    }

    [Fact]
    public void SwitchingOnWritesTheDefaultLengthInSeconds()
    {
        var vm = new TranscriptionViewModel();

        vm.LimitRecordingDuration = true;

        Assert.Equal(RecordingLimit.DefaultMinutes * 60, vm.MaxRecordingDurationSeconds);
    }

    [Fact]
    public void OffThenOnRestoresTheLastLength()
    {
        var vm = new TranscriptionViewModel();
        vm.LimitRecordingDuration = true;
        vm.MaxRecordingDurationMinutes = 45;

        vm.LimitRecordingDuration = false;
        Assert.Equal(0, vm.MaxRecordingDurationSeconds);

        vm.LimitRecordingDuration = true;
        Assert.Equal(45 * 60, vm.MaxRecordingDurationSeconds);
    }

    [Fact]
    public void LengthEditedWhileOffIsKeptForTheNextSwitchOn()
    {
        var vm = new TranscriptionViewModel();

        vm.MaxRecordingDurationMinutes = 15;
        Assert.Equal(0, vm.MaxRecordingDurationSeconds);

        vm.LimitRecordingDuration = true;
        Assert.Equal(15 * 60, vm.MaxRecordingDurationSeconds);
    }

    [Theory]
    [InlineData(10800, 120)]
    [InlineData(20, 1)]
    [InlineData(5400, 90)]
    public void StoredValueOutsideTheRangeShowsAtTheNearestEnd(int storedSeconds, int shownMinutes)
    {
        var vm = new TranscriptionViewModel { MaxRecordingDurationSeconds = storedSeconds };

        Assert.True(vm.LimitRecordingDuration);
        Assert.Equal(shownMinutes, vm.MaxRecordingDurationMinutes);
        Assert.Equal(storedSeconds, vm.MaxRecordingDurationSeconds);
    }

    [Fact]
    public void TypedLengthIsClampedToTheRange()
    {
        var vm = new TranscriptionViewModel();
        vm.LimitRecordingDuration = true;

        vm.MaxRecordingDurationMinutes = 500;
        Assert.Equal(RecordingLimit.MaxMinutes * 60, vm.MaxRecordingDurationSeconds);

        vm.MaxRecordingDurationMinutes = 0;
        Assert.Equal(RecordingLimit.MinMinutes * 60, vm.MaxRecordingDurationSeconds);
    }

    [Fact]
    public void ClearedFieldIsIgnored()
    {
        var vm = new TranscriptionViewModel();
        vm.LimitRecordingDuration = true;

        vm.MaxRecordingDurationMinutes = double.NaN;

        Assert.Equal(RecordingLimit.DefaultMinutes * 60, vm.MaxRecordingDurationSeconds);
    }
}
