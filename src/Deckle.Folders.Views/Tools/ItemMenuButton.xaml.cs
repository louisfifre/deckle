using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Folders.Views;

// The button of three dots of one row or tile, in the three displays of the
// file tool, in the photo tool's gallery and in the map's list. It shows while the pointer is
// over the row, while the row is selected, while the keyboard's focus is on
// the row or on it, and always once a finger has touched a row, which has no
// pointer to hover with; otherwise it is transparent in its place: the room it
// takes never changes. The keyboard reaches the same menu with Shift+F10 and
// the context menu key, which the tool's view hears.
//
// The row is the display's container (a ListViewItem or a GridViewItem),
// found above the control once it is in the tree; its hover, focus and
// selection are heard there, so the whole row reveals the button, not only its
// corner. A pointer focus does not count: a row clicked and then left by the
// pointer hides it again unless it stays selected, as a keyboard focus would
// not.
//
// The button says its action in a tooltip, and its accessible name adds the
// item's name, so a screen reader says which row it acts on.
internal sealed partial class ItemMenuButton : UserControl
{
    public const double ReservedWidth = 32;

    // Whether the last pointer heard on a row was a finger, for every button:
    // touching one row says how the person works, and a mouse heard again
    // says they are back to it.
    private static bool s_touch;
    private static event Action? TouchChanged;

    private SelectorItem? _row;
    private long _selectedToken;
    private bool _pointerOver;
    private bool _keyboardFocus;
    private bool _selected;

    public ItemMenuButton()
    {
        InitializeComponent();
        Width = ReservedWidth;
        MoreIcon.Glyph = FoldersGlyphs.More;
        ToolTipService.SetToolTip(MoreButton, FoldersText.Get("Files_More"));
        AutomationProperties.SetName(MoreButton, FoldersText.Get("Files_More"));
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        DataContextChanged += OnDataContextChanged;
    }

    // Raised with this control as the sender; its DataContext is the row's
    // item, a FileRow, a PhotoTile or a MapRow.
    public event RoutedEventHandler? MenuClick;

    // Over a picture (the gallery's tiles): the frame that keeps the dots
    // readable whatever is under them.
    public bool OverContent
    {
        get => Frame.Background is not null;
        set
        {
            Frame.Background = value ? Resource<Brush>("AcrylicInAppFillColorDefaultBrush") : null;
            Frame.BorderBrush = value ? Resource<Brush>("CardStrokeColorDefaultBrush") : null;
            Frame.BorderThickness = new Thickness(value ? 1 : 0);
        }
    }

    // The pointer came over the row or left it; the self-check takes this
    // path to photograph a row with its button.
    internal void SetPointerOver(bool over)
    {
        _pointerOver = over;
        Show();
    }

    private void Show() => Opacity = _pointerOver || _keyboardFocus || _selected || s_touch ? 1 : 0;

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        TouchChanged -= Show;
        TouchChanged += Show;
        SelectorItem? row = RowOf(this);
        if (ReferenceEquals(row, _row))
        {
            Show();
            return;
        }
        Detach();
        _row = row;
        if (row is null)
        {
            Show();
            return;
        }
        row.PointerEntered += OnRowPointer;
        row.PointerExited += OnRowPointerLeft;
        row.PointerCanceled += OnRowPointerLeft;
        // Handled too: the item takes the press it selects with.
        row.AddHandler(PointerPressedEvent, new PointerEventHandler(OnRowPointerPressed), true);
        row.GotFocus += OnRowGotFocus;
        row.LostFocus += OnRowLostFocus;
        _selectedToken = row.RegisterPropertyChangedCallback(SelectorItem.IsSelectedProperty, OnRowSelectedChanged);
        _selected = row.IsSelected;
        Show();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        TouchChanged -= Show;
        Detach();
        _pointerOver = false;
        _keyboardFocus = false;
        _selected = false;
        Show();
    }

    private void Detach()
    {
        if (_row is not { } row) return;
        row.PointerEntered -= OnRowPointer;
        row.PointerExited -= OnRowPointerLeft;
        row.PointerCanceled -= OnRowPointerLeft;
        row.RemoveHandler(PointerPressedEvent, new PointerEventHandler(OnRowPointerPressed));
        row.GotFocus -= OnRowGotFocus;
        row.LostFocus -= OnRowLostFocus;
        row.UnregisterPropertyChangedCallback(SelectorItem.IsSelectedProperty, _selectedToken);
        _row = null;
    }

    private void OnRowPointer(object sender, PointerRoutedEventArgs e)
    {
        NoteDevice(e);
        SetPointerOver(true);
    }

    private void OnRowPointerPressed(object sender, PointerRoutedEventArgs e) => NoteDevice(e);

    // Pressing a button captures the pointer, which is still over the row: a
    // lost capture is not an exit, and is not heard. Exited still comes when
    // the pointer leaves.
    private void OnRowPointerLeft(object sender, PointerRoutedEventArgs e) => SetPointerOver(false);

    private static void NoteDevice(PointerRoutedEventArgs e)
    {
        bool touch = e.Pointer.PointerDeviceType == Microsoft.UI.Input.PointerDeviceType.Touch;
        if (touch == s_touch) return;
        s_touch = touch;
        TouchChanged?.Invoke();
    }

    private void OnRowSelectedChanged(DependencyObject sender, DependencyProperty property)
    {
        _selected = _row?.IsSelected ?? false;
        Show();
    }

    private void OnRowGotFocus(object sender, RoutedEventArgs e)
    {
        _keyboardFocus = e.OriginalSource is UIElement { FocusState: FocusState.Keyboard };
        Show();
    }

    // Focus moving from the row to the button stays inside the row.
    private void OnRowLostFocus(object sender, RoutedEventArgs e)
    {
        if (_row is { XamlRoot: { } root } row
            && FocusManager.GetFocusedElement(root) is DependencyObject focused
            && IsInside(focused, row))
            return;
        _keyboardFocus = false;
        Show();
    }

    // A recycled container shows another item: its name follows, and what it
    // showed for the last one is dropped.
    private void OnDataContextChanged(FrameworkElement sender, DataContextChangedEventArgs args)
    {
        string name = args.NewValue switch
        {
            FileRow row => row.Name,
            PhotoTile tile => tile.Name,
            MapRow row => row.Name,
            _ => "",
        };
        AutomationProperties.SetName(MoreButton, FoldersText.Format("Files_More_Name_Format", name));
    }

    private void OnMoreClick(object sender, RoutedEventArgs e) => MenuClick?.Invoke(this, e);

    private static SelectorItem? RowOf(DependencyObject element)
    {
        for (DependencyObject? parent = VisualTreeHelper.GetParent(element); parent is not null; parent = VisualTreeHelper.GetParent(parent))
        {
            if (parent is SelectorItem item) return item;
        }
        return null;
    }

    private static bool IsInside(DependencyObject element, DependencyObject ancestor)
    {
        for (DependencyObject? e = element; e is not null; e = VisualTreeHelper.GetParent(e))
        {
            if (ReferenceEquals(e, ancestor)) return true;
        }
        return false;
    }

    private static T Resource<T>(string key) => (T)Application.Current.Resources[key];
}
