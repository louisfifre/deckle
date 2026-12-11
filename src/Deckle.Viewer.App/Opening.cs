using System.Diagnostics;
using Deckle.Viewer.Door;
using Deckle.Viewer.Geometry;

namespace Deckle.Viewer.App;

// The first picture, asked from the door as soon as the process starts, so
// that its decoding runs while WinUI builds the window. It is asked within the
// work area of the display under the pointer, where the window will open.
internal sealed class Opening
{
    public string? Path { get; }
    public Win32.Rect Work { get; }
    public double Scale { get; }
    public Task<DoorState> Door { get; }
    public Task<DoorResult<DoorPicture>>? Picture { get; }
    public long DoorMs { get; private set; }

    public Opening(string? path)
    {
        Path = path;
        (Work, Scale) = Win32.PointerDisplay();
        Door = Task.Run(PictureDoor.Check);
        if (path is null) return;
        (uint w, uint h) = WindowFit.Bounds(Work.Right - Work.Left, Work.Bottom - Work.Top, Scale);
        Picture = Door.ContinueWith(door =>
        {
            if (door.Result != DoorState.Ready) return default;
            long t = Stopwatch.GetTimestamp();
            DoorResult<DoorPicture> result = PictureDoor.Picture(path, w, h);
            DoorMs = (long)Stopwatch.GetElapsedTime(t).TotalMilliseconds;
            return result;
        }, TaskScheduler.Default);
    }
}
