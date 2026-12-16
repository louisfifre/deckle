using System;
using System.Threading;
using System.Threading.Tasks;

namespace Deckle.Audio;

public sealed class ListeningTester : IDisposable
{
    public const int TakeSeconds = 6;

    private readonly object _lock = new();
    private CancellationTokenSource? _playCts;
    private bool _disposed;

    public async Task<ListeningTake?> RecordAsync(string endpointId, CancellationToken ct = default)
    {
        StopPlayback();

        using var capture = new MicrophoneCapture();
        var host = new TakeHost(endpointId, TakeSeconds);

        CaptureResult result = await Task.Run(() => capture.Record(host, ct), ct).ConfigureAwait(false);

        if (result.Outcome == CaptureOutcome.MicError || result.Pcm.Length == 0) return null;

        return new ListeningTake(result.Pcm);
    }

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

    private sealed class TakeHost(string endpointId, int seconds) : IAudioRecordingHost
    {
        public string AudioInputEndpointId => endpointId;
        public int MaxRecordingDurationSeconds => seconds;
        public double VoiceLevelDbfs => CaptureSettingsService.Instance.Current.VoiceLevelDbfs;
        public string RecordingPurpose => "listening_test";
    }
}
