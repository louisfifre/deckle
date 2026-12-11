using System.Diagnostics;
using System.Runtime.InteropServices.WindowsRuntime;
using Deckle.Localization;
using Deckle.Viewer.Door;
using Deckle.Viewer.Geometry;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics;

namespace Deckle.Viewer.App;

// The viewer's window: the picture and nothing else. No title bar, no button,
// no text; the system's border and rounded corners. The window takes the
// picture's shape, as large as the work area allows less a margin, centred.
// The picture sits in a ScrollView, the system's own zoom and pan, so that a
// trackpad's pinch and two-finger moves get the system's feel.
internal sealed partial class ViewerWindow : Window
{
    private readonly Opening _opening;
    private readonly Action _onFirstFrame;
    private readonly Grid _root;
    private readonly ScrollView _scroll;
    private readonly Image _image;
    private readonly TextBlock _message;
    private readonly nint _hwnd;
    private readonly long _windowTimestamp;

    private string? _path;
    private DoorPicture? _shown;
    private DoorFolder? _folder;
    private int _at;
    // Each picture asked gets the next number; an answer for an older one is dropped.
    private int _generation;
    private bool _wholeAsked;
    private bool _fullScreen;

    public ViewerWindow(Opening opening, Action onFirstFrame)
    {
        _windowTimestamp = Stopwatch.GetTimestamp();
        _opening = opening;
        _onFirstFrame = onFirstFrame;

        _image = new Image
        {
            Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _scroll = new ScrollView
        {
            Content = _image,
            ContentOrientation = ScrollingContentOrientation.None,
            ZoomMode = ScrollingZoomMode.Enabled,
            MinZoomFactor = 1,
            MaxZoomFactor = 32,
            HorizontalScrollBarVisibility = ScrollingScrollBarVisibility.Hidden,
            VerticalScrollBarVisibility = ScrollingScrollBarVisibility.Hidden,
            // The wheel of a mouse zooms here instead of scrolling: Input.cs takes it.
            IgnoredInputKinds = ScrollingInputKinds.MouseWheel,
            IsTabStop = true,
        };
        _message = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(24),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            TextAlignment = TextAlignment.Center,
            Visibility = Visibility.Collapsed,
        };
        _root = new Grid { Background = new SolidColorBrush(Colors.Black) };
        _root.Children.Add(_scroll);
        _root.Children.Add(_message);
        Content = _root;

        _hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        UseFramelessPresenter();
        AppWindow.Changed += (_, e) =>
        {
            if (e.DidSizeChange) LayoutPicture();
        };
        _scroll.ViewChanged += (_, _) => AskWholeWhenZoomed();
        // The keys reach the window only through a focused element: the view
        // takes the focus each time the window becomes the active one.
        Activated += (_, e) =>
        {
            if (e.WindowActivationState != WindowActivationState.Deactivated) _scroll.Focus(FocusState.Programmatic);
        };
        WireInput();
        KeepShapeOnResize();
    }

    private void UseFramelessPresenter()
    {
        // The content covers the whole window, where the title bar would be.
        ExtendsContentIntoTitleBar = true;
        var presenter = OverlappedPresenter.Create();
        presenter.SetBorderAndTitleBar(hasBorder: true, hasTitleBar: false);
        AppWindow.SetPresenter(presenter);
    }

    public async Task OpenFirstAsync()
    {
        DoorState door = await _opening.Door;
        if (door != DoorState.Ready)
        {
            ShowMessage(Loc.Get(door == DoorState.Missing ? "Door_Missing" : "Door_UnknownVersion"));
            Activate();
            _onFirstFrame();
            DeckleViewerSource.Log.DoorUnavailable(door.ToString());
            return;
        }
        if (_opening.Path is null)
        {
            ShowMessage(Loc.Get("Viewer_NoFile"));
            Activate();
            return;
        }
        DoorResult<DoorPicture> result = await _opening.Picture!;
        Present(_opening.Path, result, _opening.DoorMs);
        Activate();
        MeasureFirstFrame();
        _ = LoadFolderAsync(_opening.Path);
    }

    private async Task LoadFolderAsync(string path)
    {
        DoorResult<DoorFolder> folder = await Task.Run(() => PictureDoor.Folder(path));
        if (folder.Value is null || _path != path) return;
        _folder = folder.Value;
        _at = folder.Value.At;
    }

    // The image before (-1) or after (+1) in the folder, wrapping around.
    private async void Step(int by)
    {
        if (_folder is not { Files.Count: > 1 } folder) return;
        _at = ((_at + by) % folder.Files.Count + folder.Files.Count) % folder.Files.Count;
        string path = folder.Files[_at];
        int generation = ++_generation;
        (uint w, uint h) = PictureBounds();
        long t = Stopwatch.GetTimestamp();
        DoorResult<DoorPicture> result = await Task.Run(() => PictureDoor.Picture(path, w, h));
        if (generation != _generation) return;
        Present(path, result, (long)Stopwatch.GetElapsedTime(t).TotalMilliseconds);
    }

    // What the door is asked for: what the screen can show of a picture.
    private (uint, uint) PictureBounds()
    {
        DisplayArea area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest);
        RectInt32 r = _fullScreen ? area.OuterBounds : area.WorkArea;
        return _fullScreen ? ((uint)r.Width, (uint)r.Height) : WindowFit.Bounds(r.Width, r.Height, Scale);
    }

    private double Scale => _root.XamlRoot?.RasterizationScale ?? _opening.Scale;

    private void Present(string path, DoorResult<DoorPicture> result, long doorMs)
    {
        _path = path;
        Title = Path.GetFileName(path);
        if (result.Value is not { } picture)
        {
            _shown = null;
            _image.Source = null;
            ShowMessage(string.Format(Loc.Get("Picture_Unreadable_Format"), Path.GetFileName(path)));
            if (!_fullScreen) FitWindow(640, 360, scaleBy: Scale);
            DeckleViewerSource.Log.PictureFailed(result.Failure?.Kind ?? "unknown");
            return;
        }
        _message.Visibility = Visibility.Collapsed;
        _scroll.Visibility = Visibility.Visible;
        _shown = picture;
        _wholeAsked = picture.IsWhole;
        _image.Source = Bitmap(picture);
        _scroll.ZoomTo(1, null, new ScrollingZoomOptions(ScrollingAnimationMode.Disabled));
        if (!_fullScreen) FitWindowToPicture();
        LayoutPicture();
        DeckleViewerSource.Log.PictureShown(picture.Format, picture.Width, picture.Height, picture.FullWidth, picture.FullHeight, doorMs);
    }

    private static WriteableBitmap Bitmap(DoorPicture picture)
    {
        var bitmap = new WriteableBitmap(picture.Width, picture.Height);
        using (Stream stream = bitmap.PixelBuffer.AsStream())
        {
            stream.Write(picture.Pixels, 0, picture.Pixels.Length);
        }
        bitmap.Invalidate();
        return bitmap;
    }

    // A picture shown smaller than it is gets its whole pixels once the person
    // zooms in, so that a close look is sharp.
    private async void AskWholeWhenZoomed()
    {
        if (_wholeAsked || _shown is null || _path is null || _scroll.ZoomFactor <= 1.01f) return;
        _wholeAsked = true;
        int generation = _generation;
        string path = _path;
        DoorResult<DoorPicture> whole = await Task.Run(() => PictureDoor.Picture(path, 0, 0));
        if (generation != _generation || whole.Value is null) return;
        _shown = whole.Value;
        _image.Source = Bitmap(whole.Value);
    }

    private void ShowMessage(string text)
    {
        _message.Text = text;
        _message.Visibility = Visibility.Visible;
        _scroll.Visibility = Visibility.Collapsed;
        _root.Background = (Brush)Application.Current.Resources["ApplicationPageBackgroundThemeBrush"];
        if (!_fullScreen) FitWindow(640, 360, scaleBy: _opening.Scale);
    }

    private void FitWindowToPicture()
    {
        if (_shown is null) return;
        _root.Background = new SolidColorBrush(Colors.Black);
        DisplayArea area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest);
        (int w, int h) = WindowFit.Fit(_shown.FullWidth, _shown.FullHeight, area.WorkArea.Width, area.WorkArea.Height, Scale);
        FitWindow(w, h, scaleBy: 1);
    }

    // Sizes the client area (physical pixels, or DIPs times scaleBy) and centres the window in the work area.
    private void FitWindow(int width, int height, double scaleBy)
    {
        (int extraW, int extraH) = Win32.FrameExtra(_hwnd);
        int w = (int)Math.Round(width * scaleBy) + extraW, h = (int)Math.Round(height * scaleBy) + extraH;
        RectInt32 work = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
        AppWindow.MoveAndResize(new RectInt32(work.X + (work.Width - w) / 2, work.Y + (work.Height - h) / 2, w, h));
    }

    // The picture's size in the window, in DIPs: the client area in a window
    // (which has the picture's shape), the largest fit on the screen in full screen.
    private void LayoutPicture()
    {
        if (_shown is null) return;
        double scale = Scale;
        (int clientW, int clientH) = Win32.ClientSize(_hwnd);
        double cw = clientW / scale, ch = clientH / scale;
        double f = Math.Min(cw / _shown.FullWidth, ch / _shown.FullHeight);
        _image.Width = Math.Max(1, _shown.FullWidth * f);
        _image.Height = Math.Max(1, _shown.FullHeight * f);
    }

    private void ToggleFullScreen()
    {
        _fullScreen = !_fullScreen;
        if (_fullScreen)
        {
            AppWindow.SetPresenter(AppWindowPresenterKind.FullScreen);
        }
        else
        {
            UseFramelessPresenter();
            FitWindowToPicture();
        }
        _scroll.ZoomTo(1, null, new ScrollingZoomOptions(ScrollingAnimationMode.Disabled));
        LayoutPicture();
        UpdateMenuWords();
    }
}
