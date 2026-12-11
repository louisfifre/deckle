using System.Threading;
using System.Threading.Tasks;
using Deckle.Audio;

namespace Deckle.Audio;

public sealed class MicLevelTester
{
    public const int DefaultMeasureSeconds = 5;

    public async Task<MicLevelAssessment> MeasureAsync(
        string endpointId,
        PreprocessingSettings settings,
        double voiceLevelDbfs,
        int seconds = DefaultMeasureSeconds,
        CancellationToken ct = default)
    {
        using var capture = new MicrophoneCapture();
        var host = new MeasureHost(endpointId, seconds, voiceLevelDbfs);

        CaptureResult result = await Task.Run(() => capture.Record(host, ct), ct).ConfigureAwait(false);

        if (result.Outcome == CaptureOutcome.MicError || result.Pcm.Length == 0)
        {
            return MicLevelCheck.NoSignal(settings, voiceLevelDbfs);
        }

        return MicLevelCheck.Assess(result.Pcm, settings, voiceLevelDbfs);
    }

    private sealed class MeasureHost(string endpointId, int seconds, double voiceLevelDbfs) : IAudioRecordingHost
    {
        public string AudioInputEndpointId => endpointId;
        public int MaxRecordingDurationSeconds => seconds;
        public double VoiceLevelDbfs => voiceLevelDbfs;
        public string RecordingPurpose => "level_test";
    }
}
