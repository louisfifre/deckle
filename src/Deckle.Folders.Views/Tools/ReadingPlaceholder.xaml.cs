using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Folders.Views;

public sealed partial class ReadingPlaceholder : UserControl
{
    public static readonly TimeSpan Delay = TimeSpan.FromMilliseconds(150);

    private static readonly double[] Widths =
    [
        168, 232, 124, 196, 148, 260, 180, 112, 216, 156, 136, 240,
        172, 204, 128, 224, 160, 188, 116, 248, 144, 208, 176, 132,
    ];

    private readonly DispatcherQueueTimer _timer;

    public ReadingPlaceholder()
    {
        InitializeComponent();
        AutomationProperties.SetAccessibilityView(this, AccessibilityView.Raw);
        ListShapes.ItemsSource = Widths.Take(16).ToArray();
        LargeShapes.ItemsSource = Widths.Take(12).ToArray();
        TileShapes.ItemsSource = Widths.ToArray();
        _timer = DispatcherQueue.GetForCurrentThread().CreateTimer();
        _timer.Interval = Delay;
        _timer.IsRepeating = false;
        _timer.Tick += (_, _) =>
        {
            _timer.Stop();
            Visibility = Visibility.Visible;
        };
    }

    public bool IsShown => Visibility == Visibility.Visible;

    public FileListDisplay Display { get; private set; } = FileListDisplay.List;

    public void Begin(FileListDisplay display, bool immediate = false)
    {
        Display = display;
        ListShapes.Visibility = display == FileListDisplay.List ? Visibility.Visible : Visibility.Collapsed;
        LargeShapes.Visibility = display == FileListDisplay.LargeRows ? Visibility.Visible : Visibility.Collapsed;
        TileShapes.Visibility = display == FileListDisplay.Gallery ? Visibility.Visible : Visibility.Collapsed;
        _timer.Stop();
        if (immediate)
        {
            Visibility = Visibility.Visible;
            return;
        }
        if (IsShown) return;
        _timer.Start();
    }

    public void End()
    {
        _timer.Stop();
        Visibility = Visibility.Collapsed;
    }

    private void OnShapesSizeChanged(object sender, SizeChangedEventArgs e) =>
        Shapes.Clip = new RectangleGeometry { Rect = new Windows.Foundation.Rect(0, 0, e.NewSize.Width, e.NewSize.Height) };

    internal int ShapeCountForReview => Display switch
    {
        FileListDisplay.List => ListShapes.Items.Count,
        FileListDisplay.LargeRows => LargeShapes.Items.Count,
        _ => TileShapes.Items.Count,
    };
}
