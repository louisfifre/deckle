namespace Deckle.Audio;

public interface IMicrophoneCapture : IDisposable
{
    event Action<float>? AudioLevel;
    event Action<CaptureFrame>? Frame;
    event Action? CaptureStarted;
    event Action? LowAudioDetected;

    event Action<CaptureLevel>? Level { add { } remove { } }
    event Action<CaptureSource>? Opened { add { } remove { } }

    ProbeResult Probe(string endpointId);
    CaptureResult Record(IAudioRecordingHost host, CancellationToken cancellationToken);
}
