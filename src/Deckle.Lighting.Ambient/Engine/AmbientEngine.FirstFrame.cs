using System.Diagnostics;
using Deckle.Vision;

namespace Deckle.Lighting.Ambient;

public sealed partial class AmbientEngine
{
    private FrameSampler? EnsureSampler(ScreenCaptureService? capture)
    {
        var existing = Volatile.Read(ref _sampler);
        if (existing is not null) return existing;

        var device = capture?.Device;
        if (capture is null || device is null) return null;

        var fresh = new FrameSampler(
            device,
            capture.ContentSize,
            capture.ActiveFormat,
            capture.PeakLuminance);

        var winner = Interlocked.CompareExchange(ref _sampler, fresh, null);
        if (winner is null) return fresh;

        _ = DisposeSupersededSamplerAsync(fresh);
        return winner;
    }

    private long _frameClockStart;
    private long _firstFrameTicks;

    private void StartFrameClock(long now)
    {
        Volatile.Write(ref _firstFrameTicks, 0);
        Volatile.Write(ref _frameClockStart, now);
    }

    private void NoteFrameSampled()
    {
        if (Volatile.Read(ref _firstFrameTicks) != 0) return;
        Interlocked.CompareExchange(ref _firstFrameTicks, Stopwatch.GetTimestamp(), 0);
    }

    private long FirstFrameMs()
    {
        long first = Volatile.Read(ref _firstFrameTicks);
        if (first == 0) return -1;
        return ElapsedMs(Volatile.Read(ref _frameClockStart), first);
    }

    private static long ElapsedMs(long from, long to)
        => (to - from) * 1000 / Stopwatch.Frequency;
}
