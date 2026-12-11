namespace Deckle.Audio.Internal;

internal sealed class PortAudioCaptureEndpoint : ICaptureEndpoint
{
    private nint _stream;

    public PortAudioCaptureEndpoint(nint stream, CaptureEndpointInfo info)
    {
        _stream = stream;
        Info = info;
    }

    public CaptureEndpointInfo Info { get; }

    public int Start() => PortAudioHost.Invoke(() =>
        PortAudioHost.ReasonOf(PortAudioInterop.Pa_StartStream(_stream)));

    public int Stop() => PortAudioHost.Invoke(() =>
        PortAudioHost.ReasonOf(PortAudioInterop.Pa_StopStream(_stream)));

    public int Available()
    {
        int available = PortAudioInterop.Pa_GetStreamReadAvailable(_stream);
        return available >= 0 ? available : PortAudioHost.ReasonOf(available);
    }

    public unsafe int Read(Span<float> interleaved, int frames)
    {
        if (interleaved.Length < frames * Info.Format.Channels)
            throw new ArgumentException("The destination is shorter than the frames to read.", nameof(interleaved));

        fixed (float* destination = interleaved)
        {
            int error = PortAudioInterop.Pa_ReadStream(_stream, destination, (uint)frames);
            return error == 0 ? 0 : PortAudioHost.ReasonOf(error);
        }
    }

    public void Dispose()
    {
        nint stream = Interlocked.Exchange(ref _stream, 0);
        if (stream == 0) return;
        PortAudioHost.Invoke(() =>
        {
            PortAudioInterop.Pa_CloseStream(stream);
            PortAudioHost.StreamClosed();
            return 0;
        });
    }
}
