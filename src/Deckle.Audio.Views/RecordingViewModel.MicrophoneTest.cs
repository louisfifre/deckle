using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Threading.Tasks;
using Deckle.Localization;

namespace Deckle.Audio.Views;

// ── Microphone test ─────────────────────────────────────────────────────────
//
// One test, on the voice meter (maintainer, 2026-12-11: Listen, Measure and
// Record did the same thing three ways). Listen opens the microphone; while it
// listens the meter keeps the last ListeningTester.TakeSeconds it heard, and
// when it stops it hands them here as the take. The take gives the level
// verdict, read against the voice level and the pre-processing target, and can
// be played back on the default output device, raw or pre-processed. Nothing
// is saved, nothing is transcribed: the take lives in memory on this
// ViewModel, which lives as long as the cached page.
public partial class RecordingViewModel
{
    private readonly ListeningTester _listeningTester = new();
    private ListeningTake? _listeningTake;

    // Set by the meter while its microphone is open.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanPlayBack), nameof(ShowsPlaybackChoice))]
    public partial bool IsListening { get; set; }

    partial void OnIsListeningChanged(bool value)
    {
        if (!value) return;
        // The speakers must not be heard in the new take, and the verdict of
        // the previous one no longer describes what the meter shows.
        StopListeningPlayback();
        ClearMicResult();
        PlaybackFailed = false;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanPlayBack), nameof(ShowsPlaybackChoice))]
    public partial bool HasListeningTake { get; set; }

    // Page state, not a setting: whether Play back renders the take through
    // the pre-processing. Read only while the pre-processing is on.
    [ObservableProperty]
    public partial bool PlaysBackWithPreprocessing { get; set; } = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMicCheckNote))]
    public partial bool PlaybackFailed { get; set; }

    // While listening, Play back stops the microphone first and plays what it
    // just heard, so it is offered before the first take exists.
    public bool CanPlayBack => IsListening || HasListeningTake;

    public bool ShowsPlaybackChoice => CanPlayBack && PreprocessingEnabled;

    // 0 the raw take, 1 the take through the current pre-processing
    // (ListeningTake.Render).
    public double PlaybackStrength => PreprocessingEnabled && PlaysBackWithPreprocessing ? 1.0 : 0.0;

    // Raised on the UI thread when Play back needs the meter to stop, so the
    // take it plays is the one just heard.
    public event EventHandler? ListeningStopRequested;

    // Called by the meter when it stops, with the last seconds it heard. An
    // empty take (the microphone never opened) keeps the previous one.
    public void TakeListened(float[] samples)
    {
        if (samples.Length == 0) return;
        _listeningTake = new ListeningTake(samples);
        HasListeningTake = true;
        var capture = CaptureSettingsService.Instance.Current;
        ShowMicResult(MicLevelCheck.Assess(samples, capture.Preprocessing, capture.VoiceLevelDbfs));
    }

    private void ShowMicResult(MicLevelAssessment a)
    {
        ClearMicResult();
        if (!a.HasSignal)
        {
            AdviceError = true;
            return;
        }

        // Raw → processed (averages over the take), then where the loudest
        // tenth of the 50 ms frames sits against the voice level, which
        // applies per frame, "above" or "below" by sign. Rounded to whole dB as
        // integers, so a margin just under zero never reads -0.
        int margin = (int)Math.Round(a.VoiceMarginDb);
        MicResultDetail = Loc.Format(
            margin >= 0 ? "RecordingPageMicResultAbove_Format" : "RecordingPageMicResultBelow_Format",
            (int)Math.Round(a.RawRmsDbfs),
            (int)Math.Round(a.ProcessedRmsDbfs),
            Math.Abs(margin));

        AdviceRecommended = a.Advice == PreprocessingAdvice.Recommended;
        AdviceMarginal    = a.Advice == PreprocessingAdvice.Marginal;
        AdviceNotNeeded   = a.Advice == PreprocessingAdvice.NotNeeded;
    }

    // AllowConcurrentExecutions: a second click while a clip plays restarts it
    // (PlayAsync cancels the clip in flight) instead of waiting for its end.
    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task PlayBackAsync()
    {
        if (IsListening) ListeningStopRequested?.Invoke(this, EventArgs.Empty);
        if (_listeningTake is null) return;
        var (samples, levels) = PreparePlayback(_listeningTake, CaptureSettingsService.Instance.Current.Preprocessing);
        int run = ++_playbackRun;
        PlayingLevels = levels;
        try
        {
            PlaybackFailed = !await _listeningTester.PlayAsync(samples);
        }
        finally
        {
            if (run == _playbackRun) PlayingLevels = null;
        }
    }

    private int _playbackRun;

    [ObservableProperty]
    public partial TakeLevels? PlayingLevels { get; set; }

    internal (float[] Samples, TakeLevels Levels) PreparePlayback(ListeningTake take, PreprocessingSettings settings)
    {
        float[]? processed = PreprocessingEnabled ? take.Render(1.0, settings) : null;
        float[] samples = processed is not null && PlaybackStrength == 1.0 ? processed : take.Render(0.0, settings);
        return (samples, new TakeLevels(LevelEnvelope.Of(take.Raw), processed is null ? null : LevelEnvelope.Of(processed)));
    }

    // Called by the page when the user navigates away: the clip must not keep
    // playing behind another Settings page.
    public void StopListeningPlayback()
    {
        _listeningTester.StopPlayback();
        _playbackRun++;
        PlayingLevels = null;
    }
}

public sealed record TakeLevels(double[] Raw, double[]? Processed);
