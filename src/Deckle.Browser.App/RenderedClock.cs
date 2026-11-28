using System.Diagnostics;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Browser.App;

// One clock for every timed press of the quality rubric's D1: from the press of
// a control to the first frame the XAML framework renders with the result. It is
// read on the rendering clock, CompositionTarget.Rendered, which fires on the UI
// thread just after a frame is rendered; never by a poll. Both ends are
// Stopwatch.GetTimestamp(): the press just before the control is pressed, the
// frame inside the event on the first frame where the result holds.
//
// What it is not: the physical click before the press and the display's scan-out
// after the frame are outside it (the rubric's D1 preamble says so).
internal readonly record struct RenderedPress(
    bool Pressed, double Ms, int Frames, double FrameDurationMs, bool TimedOut,
    DateTimeOffset PressUtc, DateTimeOffset? FrameUtc);

internal static class RenderedClock
{
    // A press whose result is not on a frame by then is a timed-out press: it
    // keeps this value as its time and is told apart by its flag.
    public const int TimeoutMs = 3000;

    // press: the press itself (a control's automation peer, or the handler a key
    // would run); false when it offered nothing to press, and then no frame is
    // waited for. resultHolds: read on the UI thread at each rendered frame, it
    // must be false until the press has been made.
    public static async Task<RenderedPress> PressToFrameAsync(Func<bool> press, Func<bool> resultHolds)
    {
        var frameSeen = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int frames = 0;
        long pressAt;
        long frameAt = 0;
        DateTimeOffset frameUtc = default;
        TimeSpan frameDuration = default;
        bool done = false;

        // On the UI thread, just after a frame is rendered.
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
