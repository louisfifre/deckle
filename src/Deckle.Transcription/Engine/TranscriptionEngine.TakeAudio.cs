using Deckle.Audio;

namespace Deckle.Transcription;

public sealed partial class TranscriptionEngine
{
    private readonly TakeAudioRecoveryStore? _takeAudio;

    private TakeAudioRecorder? _takeAudioRecorder;
    private Action<CaptureFrame>? _takeAudioFeed;

    private void BeginTakeAudio()
    {
        TakeAudioRecoveryStore? store = _takeAudio;
        if (store is null) return;

        TakeAudioRecorder? recorder = TakeAudioRecorder.Start(store);
        if (recorder is null) return;

        Action<CaptureFrame> feed = frame => recorder.Push(frame.Samples);
        _takeAudioRecorder = recorder;
        _takeAudioFeed = feed;
        _capture.Frame += feed;
    }

    private void SettleTakeAudio(string outcome, string reason)
    {
        TakeAudioRecorder? recorder = _takeAudioRecorder;
        if (recorder is null) return;
        _takeAudioRecorder = null;

        Action<CaptureFrame>? feed = _takeAudioFeed;
        _takeAudioFeed = null;
        if (feed is not null) _capture.Frame -= feed;

        double audioSec = recorder.Complete();
        TakeAudioRecoveryStore store = _takeAudio!;
        if (DiscardsTakeAudio(outcome, reason))
        {
            store.Delete();
            return;
        }

        DeckleWhispSource.Log.TakeAudioKept(outcome, reason, audioSec, store.Length);
    }

    internal static bool DiscardsTakeAudio(string outcome, string reason) =>
        outcome == TakeOutcomes.ClipboardOnly
        || (outcome == TakeOutcomes.None
            && reason is TakeEndReasons.NoText or TakeEndReasons.EmptyAudio);
}
