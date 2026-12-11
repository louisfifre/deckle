using System.Diagnostics;
using System.Globalization;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Viewer.App;

// The opening's measure: from the process's start, which is the moment the
// system acts on the gesture that opened the file, to the first frame that
// holds the picture. Rendering is raised before each frame is drawn, so the
// second one after the picture is set marks the frame that holds it.
internal sealed partial class ViewerWindow
{
    private int _framesSincePicture;

    private void MeasureFirstFrame()
    {
        CompositionTarget.Rendering += OnRendering;
    }

    private void OnRendering(object? sender, object e)
    {
        if (++_framesSincePicture < 2) return;
        CompositionTarget.Rendering -= OnRendering;

        DateTime now = DateTime.UtcNow;
        DateTime start = Process.GetCurrentProcess().StartTime.ToUniversalTime();
        long ms(long since) => (long)Stopwatch.GetElapsedTime(since).TotalMilliseconds;
        long toFrame = (long)(now - start).TotalMilliseconds;
        long toMain = toFrame - ms(Program.MainTimestamp);
        long toWindow = toFrame - ms(_windowTimestamp);

        _onFirstFrame();
        DeckleViewerSource.Log.OpenedTiming(toMain, toWindow, _opening.DoorMs, toFrame);

        if (Program.MeasureFile is { } file)
        {
            File.AppendAllText(file, string.Create(CultureInfo.InvariantCulture,
                $"{{\"to_main_ms\":{toMain},\"to_window_ms\":{toWindow},\"door_ms\":{_opening.DoorMs},\"to_frame_ms\":{toFrame},\"frame_utc_ticks\":{now.Ticks},\"width\":{_shown?.Width ?? 0},\"height\":{_shown?.Height ?? 0},\"full_width\":{_shown?.FullWidth ?? 0},\"full_height\":{_shown?.FullHeight ?? 0}}}\n"));
            Close();
        }
    }
}
