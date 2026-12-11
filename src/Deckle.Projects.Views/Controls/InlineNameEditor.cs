using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace Deckle.Projects.Views;

internal sealed class InlineNameEditor : UserControl
{
    public const double BoxWidth = 320;

    private const double BoxPadding = 10;

    private readonly TextBlock _text = new()
    {
        TextTrimming = TextTrimming.CharacterEllipsis,
        TextWrapping = TextWrapping.NoWrap,
        VerticalAlignment = VerticalAlignment.Center,
    };
    private readonly ContentControl _name;
    private readonly Button _pencil;
    private readonly StackPanel _atRest;
    private readonly TextBox _box;
    private readonly TextBlock _hint;
    private readonly StackPanel _editing;
    private readonly Grid _root;

    private bool _isEditing;
    private bool _pointerOver;
    private bool _keyboardFocus;

    public InlineNameEditor()
    {
        _name = new ContentControl
        {
            Content = _text,
            IsTabStop = true,
            UseSystemFocusVisuals = true,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(0),
        };
        _name.Tapped += (_, _) => BeginEdit();
        _name.KeyDown += OnNameKeyDown;
        _name.GotFocus += (_, _) => SetKeyboardFocus(_name.FocusState == FocusState.Keyboard);
        _name.LostFocus += (_, _) => SetKeyboardFocus(false);
        AutomationProperties.SetHelpText(_name, ProjectsText.Get("Project_Rename"));

        _pencil = new Button
        {
            Style = (Style)Application.Current.Resources["SubtleButtonStyle"],
            Width = 28,
            Height = 28,
            Padding = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
            Content = new FontIcon { Glyph = ProjectsGlyphs.Edit, FontSize = 14 },
            IsTabStop = false,
            Opacity = 0,
            IsHitTestVisible = false,
        };
        string rename = ProjectsText.Get("Project_Rename");
        ToolTipService.SetToolTip(_pencil, rename);
        AutomationProperties.SetName(_pencil, rename);
        AutomationProperties.SetAccessibilityView(_pencil, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        _pencil.Click += (_, _) => BeginEdit();

        _atRest = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent),
            Children = { _name, _pencil },
        };
        _atRest.PointerEntered += (_, _) => SetPointerOver(true);
        _atRest.PointerExited += (_, _) => SetPointerOver(false);

        _box = new TextBox
        {
            Width = BoxWidth,
            VerticalAlignment = VerticalAlignment.Center,
            MinHeight = 0,
            Padding = new Thickness(BoxPadding, 0, 6, 0),
            Margin = new Thickness(-(BoxPadding + 1), -1, 0, -1),
        };
        _box.KeyDown += OnBoxKeyDown;
        _box.Loaded += (_, _) =>
        {
            _box.ApplyTemplate();
            HideClearButton();
            DispatcherQueue.TryEnqueue(HideClearButton);
        };
        _box.LostFocus += (_, _) => Finish(commit: true, restoreFocus: false);

        _hint = Themed.Text("TextFillColorTertiaryBrush", "CaptionTextBlockStyle");
        _hint.VerticalAlignment = VerticalAlignment.Center;
        _hint.TextWrapping = TextWrapping.Wrap;
        _hint.Visibility = Visibility.Collapsed;

        _editing = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 12,
            Visibility = Visibility.Collapsed,
            Children = { _box, _hint },
        };

        _root = new Grid { Children = { _atRest, _editing } };
        Content = _root;
        HorizontalContentAlignment = HorizontalAlignment.Left;
    }

    public event Action<string>? Committed;

    public event Action? Ended;

    public string Text
    {
        get => _text.Text;
        set
        {
            _text.Text = value;
            AutomationProperties.SetName(_name, value);
        }
    }

    public Style? TextStyle
    {
        get => _text.Style;
        set
        {
            _text.Style = value;
            _box.FontSize = _text.FontSize;
            _box.FontWeight = _text.FontWeight;
        }
    }

    private void HideClearButton()
    {
        if (FindPart(_box, "DeleteButton") is not Button clear) return;
        clear.MinWidth = 0;
        clear.Width = 0;
        clear.Opacity = 0;
        clear.IsTabStop = false;
        clear.IsHitTestVisible = false;
    }

    private static FrameworkElement? FindPart(DependencyObject node, string name)
    {
        int count = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(node);
        for (int i = 0; i < count; i++)
        {
            DependencyObject child = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(node, i);
            if (child is FrameworkElement element && element.Name == name) return element;
            if (FindPart(child, name) is { } deeper) return deeper;
        }
        return null;
    }

    public string? HintText
    {
        get => _hint.Text;
        set
        {
            _hint.Text = value ?? "";
            _hint.Visibility = string.IsNullOrEmpty(value) ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    public bool IsEditing => _isEditing;

    public TextBox? Box => _isEditing ? _box : null;

    public void BeginEdit()
    {
        if (_isEditing) return;
        _isEditing = true;
        _box.Text = _text.Text;

        double height = _atRest.ActualHeight;
        if (height <= 0)
        {
            _atRest.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
            height = _atRest.DesiredSize.Height;
        }
        _root.MinHeight = height;

        _atRest.Visibility = Visibility.Collapsed;
        _editing.Visibility = Visibility.Visible;

        void Focus()
        {
            if (!_isEditing) return;
            _box.Focus(FocusState.Programmatic);
            _box.SelectAll();
        }

        if (IsLoaded) DispatcherQueue.TryEnqueue(Focus);
        else
        {
            void OnLoaded(object sender, RoutedEventArgs e)
            {
                Loaded -= OnLoaded;
                DispatcherQueue.TryEnqueue(Focus);
            }
            Loaded += OnLoaded;
        }
    }

    public void CancelEdit() => Finish(commit: false, restoreFocus: true);

    private void Finish(bool commit, bool restoreFocus)
    {
        if (!_isEditing) return;
        _isEditing = false;
        string typed = _box.Text.Trim();
        _editing.Visibility = Visibility.Collapsed;
        _atRest.Visibility = Visibility.Visible;
        _root.MinHeight = 0;
        if (restoreFocus) _name.Focus(FocusState.Programmatic);
        if (commit) Committed?.Invoke(typed);
        Ended?.Invoke();
    }

    private void OnBoxKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
        {
            e.Handled = true;
            Finish(commit: true, restoreFocus: true);
        }
        else if (e.Key == VirtualKey.Escape)
        {
            e.Handled = true;
            Finish(commit: false, restoreFocus: true);
        }
    }

    private void OnNameKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key is VirtualKey.Enter or VirtualKey.F2)
        {
            e.Handled = true;
            BeginEdit();
        }
    }

    private void SetPointerOver(bool over)
    {
        _pointerOver = over;
        ShowPencil();
    }

    private void SetKeyboardFocus(bool focus)
    {
        _keyboardFocus = focus;
        ShowPencil();
    }

    private void ShowPencil()
    {
        bool show = _pointerOver || _keyboardFocus;
        _pencil.Opacity = show ? 1 : 0;
        _pencil.IsHitTestVisible = show;
    }
}
