using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Folders.Views;

// The grey shapes a folder's read leaves in the centre once it has taken more
// than a moment (spec, Window 9): rows or tiles of the display shown, each a
// rounded rectangle of a name's width and a square for the icon, with no
// animation. A read that ends before the delay shows nothing at all, so a quick
// folder never flashes. The window and the tools each own one; the items
// replace it in place.
public sealed partial class ReadingPlaceholder : UserControl
{
    // How long a read may last before it shows. Explorer waits about as long
    // before it draws its own wait.
    public static readonly TimeSpan Delay = TimeSpan.FromMilliseconds(150);

    // The names' widths, varied so the shapes read as names, not as a table.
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

    // Whether the shapes are on screen at this moment.
    public bool IsShown => Visibility == Visibility.Visible;

    // The display the shapes are laid out as.
    public FileListDisplay Display { get; private set; } = FileListDisplay.List;

    // A read starts. The shapes come after the delay, or at once when the
    // read was already waited for (the window's shapes handed over to a tool's).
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
        // A read already waited for keeps its shapes as they are.
        if (IsShown) return;
        _timer.Start();
    }

    // The items are there, or the read is over: the shapes go, and a read that
    // had not reached the delay never showed them.
    public void End()
    {
        _timer.Stop();
        Visibility = Visibility.Collapsed;
    }

    // The shapes beyond the room are cut, not left over the window's edge.
    private void OnShapesSizeChanged(object sender, SizeChangedEventArgs e) =>
        Shapes.Clip = new RectangleGeometry { Rect = new Windows.Foundation.Rect(0, 0, e.NewSize.Width, e.NewSize.Height) };

    // What the self-check counts: the shapes of the layout shown.
    internal int ShapeCountForReview => Display switch
    {
        FileListDisplay.List => ListShapes.Items.Count,
        FileListDisplay.LargeRows => LargeShapes.Items.Count,
        _ => TileShapes.Items.Count,
    };
}
