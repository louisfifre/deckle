using Xunit;

namespace Deckle.Audio.Views.Tests;

// The one microphone test on the voice meter: Listen keeps the last seconds
// heard, Play back plays them raw or pre-processed. The view-model's rules,
// without a device; the view-model stays out of the settings service until
// Load, so nothing here is written.
[Trait("Category", "unit")]
public class MicrophoneTestTests
{
    [Fact]
    public void PlayBackIsOfferedOnlyWhileListeningOrOnceATakeExists()
    {
        var vm = new RecordingViewModel();
        Assert.False(vm.CanPlayBack);

        vm.IsListening = true;
        Assert.True(vm.CanPlayBack);

        vm.IsListening = false;
        Assert.False(vm.CanPlayBack);

        vm.HasListeningTake = true;
        Assert.True(vm.CanPlayBack);
    }

    [Fact]
    public void TheWithPreprocessingChoiceShowsOnlyWhileThePreprocessingIsOn()
    {
        var vm = new RecordingViewModel { HasListeningTake = true, PreprocessingEnabled = false };
        Assert.False(vm.ShowsPlaybackChoice);

        vm.PreprocessingEnabled = true;
        Assert.True(vm.ShowsPlaybackChoice);

        vm.HasListeningTake = false;
        Assert.False(vm.ShowsPlaybackChoice);
    }

    [Fact]
    public void TheChoiceIsRaisedWhenThePreprocessingTurns()
    {
        var vm = new RecordingViewModel { HasListeningTake = true };
        var raised = new List<string?>();
        vm.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        vm.PreprocessingEnabled = !vm.PreprocessingEnabled;

        Assert.Contains(nameof(RecordingViewModel.ShowsPlaybackChoice), raised);
    }

    [Theory]
    [InlineData(true, true, 1.0)]
    [InlineData(true, false, 0.0)]
    [InlineData(false, true, 0.0)]
    [InlineData(false, false, 0.0)]
    public void PlayBackIsPreprocessedOnlyWhenThePreprocessingIsOnAndTheBoxIsChecked(
        bool preprocessing, bool withPreprocessing, double strength)
    {
        var vm = new RecordingViewModel
        {
            PreprocessingEnabled = preprocessing,
            PlaysBackWithPreprocessing = withPreprocessing,
        };

        Assert.Equal(strength, vm.PlaybackStrength);
    }

    [Fact]
    public void PlayBackStartsWithThePreprocessing()
    {
        Assert.True(new RecordingViewModel().PlaysBackWithPreprocessing);
    }

    [Fact]
    public void AnEmptyTakeKeepsTheTestWithoutATake()
    {
        var vm = new RecordingViewModel();

        vm.TakeListened([]);

        Assert.False(vm.HasListeningTake);
        Assert.False(vm.HasMicCheckNote);
    }

    [Fact]
    public void ListeningAgainClearsThePreviousVerdict()
    {
        var vm = new RecordingViewModel { AdviceRecommended = true, PlaybackFailed = true, MicResultDetail = "-40 dBFS" };

        vm.IsListening = true;

        Assert.False(vm.HasMicCheckNote);
        Assert.Equal("", vm.MicResultDetail);
    }
}
