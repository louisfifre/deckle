using System.Diagnostics;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Browser.App;

internal readonly record struct RenderedPress(
    bool Pressed, double Ms, int Frames, double FrameDurationMs, bool TimedOut,
    DateTimeOffset PressUtc, DateTimeOffset? FrameUtc);

internal static class RenderedClock
{
    public const int TimeoutMs = 3000;

    public static async Task<RenderedPress> PressToFrameAsync(Func<bool> press, Func<bool> resultHolds)
    {
        var frameSeen = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int frames = 0;
        long pressAt;
        long frameAt = 0;
        DateTimeOffset frameUtc = default;
        TimeSpan frameDuration = default;
        bool done = false;

        void OnRendered(object? sender, RenderedEventArgs args)
        {
            if (done) return;
            frames++;
            if (!resultHolds()) return;
            done = true;
            frameAt = Stopwatch.GetTimestamp();
            frameUtc = DateTimeOffset.UtcNow;
            frameDuration = args.FrameDuration;
            frameSeen.TrySetResult();
        }

        CompositionTarget.Rendered += OnRendered;
        DateTimeOffset pressUtc;
        try
        {
            pressAt = Stopwatch.GetTimestamp();
            pressUtc = DateTimeOffset.UtcNow;
            if (!press()) return new RenderedPress(false, 0, frames, 0, false, pressUtc, null);
            await Task.WhenAny(frameSeen.Task, Task.Delay(TimeoutMs));
        }
        finally
        {
            CompositionTarget.Rendered -= OnRendered;
        }

        bool timedOut = !frameSeen.Task.IsCompleted;
        double ms = timedOut ? TimeoutMs : Math.Round(Stopwatch.GetElapsedTime(pressAt, frameAt).TotalMilliseconds, 1);
        return new RenderedPress(true, ms, frames, Math.Round(frameDuration.TotalMilliseconds, 1), timedOut,
            pressUtc, timedOut ? null : frameUtc);
    }
}
