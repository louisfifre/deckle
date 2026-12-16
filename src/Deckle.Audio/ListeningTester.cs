using System;
using System.Threading;
using System.Threading.Tasks;

namespace Deckle.Audio;

// ── ListeningTester ────────────────────────────────────────────────────────
//
// Plays back the Microphone page's microphone test: the last seconds the voice
// meter heard (RecentAudio, TakeSeconds long), rendered by the pure
// ListeningTake, on the default output device through SpeakerOutput. This only
// owns the threading: one CancellationTokenSource swapped under a lock, so a
// new play cancels the clip in flight.
//
// No log of its own: SpeakerOutput logs the playback on the Deckle-Audio
// provider.
public sealed class ListeningTester : IDisposable
{
    // One spoken sentence: long enough for the compressor's 150 ms release to
    // be audible, short enough to be played back at once.
    public const int TakeSeconds = 6;

    public const int TakeSamples = TakeSeconds * (int)TranscriptionPreprocessor.SampleRate;

    private readonly object _lock = new();
    private CancellationTokenSource? _playCts;
    private bool _disposed;

    // Plays `samples` (16 kHz mono) on the default render device and completes
    // when the clip ends. Cancels the previous play first. Returns false only
    // when the clip never reached the device (empty clip, device refused to
    // open or take the buffer) or the tester is disposed; a play
    // interrupted by a newer one or by StopPlayback counts as true.
    public async Task<bool> PlayAsync(float[] samples)
    {
        CancellationToken ct;
        lock (_lock)
        {
            if (_disposed) return false;
            _playCts?.Cancel();
            _playCts?.Dispose();
            _playCts = new CancellationTokenSource();
            ct = _playCts.Token;
        }

        try
        {
            return await Task.Run(
                () => SpeakerOutput.Play(samples, (int)TranscriptionPreprocessor.SampleRate, ct),
                ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Cancelled before the render thread started: interrupted, not failed.
            return true;
        }
    }

    public void StopPlayback()
    {
        lock (_lock)
        {
            _playCts?.Cancel();
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed) return;
            _disposed = true;
            _playCts?.Cancel();
            _playCts?.Dispose();
            _playCts = null;
        }
    }
}
