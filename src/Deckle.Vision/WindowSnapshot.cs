using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace Deckle.Vision;

// PrintWindow fails on composed (WinUI 3) windows, and RenderTargetBitmap omits caption buttons and backdrop.
public static class WindowSnapshot
{
    private static readonly TimeSpan FirstFrameTimeout = TimeSpan.FromSeconds(3);

    private static IDirect3DDevice? _device;
    private static bool _borderlessRequested;

    public static async Task<(int Width, int Height)> CaptureToPngAsync(nint hwnd, string path)
    {
        string step = "create_item";
        try
        {
            GraphicsCaptureItem item = WindowSnapshotInterop.CreateItemForWindow(hwnd);

            step = "create_device";
            _device ??= ScreenCaptureInterop.CreateDirect3DDevice();

            step = "request_borderless";
            await RequestBorderlessOnceAsync();

            step = "start_session";
            using var pool = Direct3D11CaptureFramePool.CreateFreeThreaded(
                _device, DirectXPixelFormat.B8G8R8A8UIntNormalized, 1, item.Size);
            var arrived = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            pool.FrameArrived += (_, _) => arrived.TrySetResult();
            using GraphicsCaptureSession session = pool.CreateCaptureSession(item);
            if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041))
                session.IsCursorCaptureEnabled = false;
            TryDropBorder(session);
            session.StartCapture();

            step = "first_frame";
            await arrived.Task.WaitAsync(FirstFrameTimeout);
            using Direct3D11CaptureFrame frame = pool.TryGetNextFrame()
                ?? throw new InvalidOperationException("The frame pool signalled a frame and held none.");

            step = "read_back";
            int width = frame.ContentSize.Width;
            int height = frame.ContentSize.Height;
            using SoftwareBitmap copy = await SoftwareBitmap.CreateCopyFromSurfaceAsync(
                frame.Surface, BitmapAlphaMode.Premultiplied);
            using SoftwareBitmap straight = SoftwareBitmap.Convert(
                copy, BitmapPixelFormat.Bgra8, BitmapAlphaMode.Straight);

            step = "encode";
            using var stream = new InMemoryRandomAccessStream();
            BitmapEncoder encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream);
            encoder.SetSoftwareBitmap(straight);
            encoder.BitmapTransform.Bounds = new BitmapBounds
            {
                X = 0,
                Y = 0,
                Width = (uint)Math.Min(width, straight.PixelWidth),
                Height = (uint)Math.Min(height, straight.PixelHeight),
            };
            await encoder.FlushAsync();

            step = "write_file";
            stream.Seek(0);
            await using (FileStream file = File.Create(path))
                await stream.AsStreamForRead().CopyToAsync(file);

            return ((int)encoder.BitmapTransform.Bounds.Width, (int)encoder.BitmapTransform.Bounds.Height);
        }
        catch (Exception ex) when (ex is not WindowSnapshotException)
        {
            throw new WindowSnapshotException(step, ex);
        }
    }

    // Windows draws a yellow border on a captured window unless the app may drop it; the border toggle exists from build 20348.
    internal static async Task RequestBorderlessOnceAsync()
    {
        if (_borderlessRequested || !OperatingSystem.IsWindowsVersionAtLeast(10, 0, 20348)) return;
        _borderlessRequested = true;
        try { await GraphicsCaptureAccess.RequestAccessAsync(GraphicsCaptureAccessKind.Borderless); }
        catch (Exception) { }
    }

    private static void TryDropBorder(GraphicsCaptureSession session)
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 20348)) return;
        try { session.IsBorderRequired = false; }
        catch (Exception) { }
    }
}

public sealed class WindowSnapshotException(string step, Exception inner)
    : Exception($"Window capture failed at {step}.", inner)
{
    public string Step { get; } = step;
}
