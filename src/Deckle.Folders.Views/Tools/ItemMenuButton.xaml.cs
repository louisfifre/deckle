using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Folders.Views;

internal sealed partial class ItemMenuButton : UserControl
{
    public const double ReservedWidth = 32;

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

    public event RoutedEventHandler? MenuClick;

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

    private void OnRowLostFocus(object sender, RoutedEventArgs e)
    {
        if (_row is { XamlRoot: { } root } row
            && FocusManager.GetFocusedElement(root) is DependencyObject focused
            && IsInside(focused, row))
            return;
        _keyboardFocus = false;
        Show();
    }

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
