using System;
using System.Collections.Generic;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.Globalization.NumberFormatting;
using Windows.System;
using Deckle.Localization;

namespace Deckle.Catalog;

public sealed partial class CurveEditor : UserControl
{
    private const int SampleCount = 96;
    private const double HandleSize = 24.0;
    private const double HandleRadius = HandleSize / 2.0;
    private const double GutterLeft = 36.0;
    private const double GutterBottom = 24.0;
    private const double PadTop = 8.0;
    private const double PadRight = 14.0;
    private const double Pad = 0.0;

    public const double DataLeftInset = GutterLeft;
    public const double DataRightInset = PadRight;
    private const double SquareSide = 220.0;
    private const double PlotColumnWidth = 360.0;
    private const double CompactPlotHeight = 210.0;
    private const double StackBelowWidth = 560.0;
    private const double AxisLegendWidth = 120.0;
    private const double Outside = 0.25;

    public const double FieldWidth = 112.0;
    private const double FieldColumnGap = 12.0;
    private const double FieldRowGap = 8.0;

    private const double StackedRowGap = 12.0;

    private const double BlockColumnGap = 32.0;
    private const double BlockRowGap = 16.0;

    private const double MinShareHeight = 240.0;
    private const double MaxShareHeight = 560.0;

    private readonly Grid _root = new();
    private readonly Grid _side = new();
    private readonly StackPanel _legend = new() { Spacing = 8, Visibility = Visibility.Collapsed };
    private readonly StackPanel _legendAfter = new() { Spacing = 8, Visibility = Visibility.Collapsed };
    private readonly StackPanel _trailing = new() { Orientation = Orientation.Horizontal, Spacing = 4, Visibility = Visibility.Collapsed };
    private readonly Border _footer = new() { Visibility = Visibility.Collapsed };
    private readonly StackPanel _footerStack = new() { Spacing = 12 };
    private UIElement? _footerContent;
    private readonly StackPanel _plotColumn = new();
    private readonly TextBlock _summary = new()
    {
        TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(0, 8, 0, 0),
        Visibility = Visibility.Collapsed,
    };
    private readonly Border _plotFrame;
    private readonly Canvas _plot = new();
    private readonly Polyline _curve;
    private readonly Line _reference;
    private readonly Line _floor;
    private readonly Line _stem1;
    private readonly Line _stem2;
    private readonly Line _guideStart;
    private readonly Line _guideEnd;
    private readonly List<FrameworkElement> _rulers = new();
    private readonly Thumb _handle1;
    private readonly Thumb _handle2;
    private readonly StackPanel _fields = new();
    private readonly Grid _pointsRow = new();
    private readonly StackPanel _axisLegend = new() { Spacing = 8, VerticalAlignment = VerticalAlignment.Top };
    private readonly List<TextBlock> _legendLetters = new();
    private readonly TextBlock _xLegendName = new();
    private readonly TextBlock _yLegendName = new();
    private readonly FrameworkElement _xLegendItem, _yLegendItem;
    private readonly NumberBox _x1Box, _y1Box, _x2Box, _y2Box;

    private double _dragX1, _dragY1, _dragX2, _dragY2;
    private Point _dragPixel;
    private bool _dragging;
    private bool _syncing;

    public event EventHandler? PointsCommitted;

    public CurveEditor()
    {
        _curve = new Polyline
        {
            StrokeThickness = 1.75,
            StrokeLineJoin = PenLineJoin.Round,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
        };
        _reference = new Line { StrokeThickness = 1.0, StrokeDashArray = new DoubleCollection { 3.0, 3.0 } };
        _floor = new Line { StrokeThickness = 1.0, StrokeDashArray = new DoubleCollection { 2.0, 3.0 }, Opacity = 0.85 };
        _stem1 = new Line { StrokeThickness = 1.0, Opacity = 0.4 };
        _stem2 = new Line { StrokeThickness = 1.0, Opacity = 0.4 };
        _guideStart = new Line { StrokeThickness = 1.0, StrokeDashArray = new DoubleCollection { 2.0, 2.0 } };
        _guideEnd = new Line { StrokeThickness = 1.0, StrokeDashArray = new DoubleCollection { 2.0, 2.0 } };

        _handle1 = BuildHandle(first: true);
        _handle2 = BuildHandle(first: false);
        _originHandle = BuildEndpointHandle(origin: true);
        _endHandle = BuildEndpointHandle(origin: false);

        _plot.Children.Add(_reference);
        _plot.Children.Add(_guideStart);
        _plot.Children.Add(_guideEnd);
        _plot.Children.Add(_floor);
        _plot.Children.Add(_curve);
        _plot.Children.Add(_stem1);
        _plot.Children.Add(_stem2);
        _plot.Children.Add(_originHandle);
        _plot.Children.Add(_endHandle);
        _plot.Children.Add(_handle1);
        _plot.Children.Add(_handle2);
        _plot.SizeChanged += (_, _) => Redraw();

        _plotFrame = new Border
        {
            Height = WideHeight,
            Child = _plot,
        };

        _x1Box = BuildField();
        _y1Box = BuildField();
        _x2Box = BuildField();
        _y2Box = BuildField();
        BuildFieldGrid();

        _axisLegend.Width = AxisLegendWidth;
        _axisLegend.Visibility = Visibility.Collapsed;
        _xLegendItem = BuildLegendItem("x", _xLegendName);
        _yLegendItem = BuildLegendItem("y", _yLegendName);
        _axisLegend.Children.Add(_xLegendItem);
        _axisLegend.Children.Add(_yLegendItem);
        _pointsRow.ColumnSpacing = 24;
        _pointsRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _pointsRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(_axisLegend, 1);
        _pointsRow.Children.Add(_fields);
        _pointsRow.Children.Add(_axisLegend);

        _side.Children.Add(_legend);
        _side.Children.Add(_pointsRow);
        _side.Children.Add(_legendAfter);
        _afterHost = _side;
        _side.Children.Add(_trailing);

        _summary.Style = Application.Current.Resources["BodyTextBlockStyle"] as Style;
        _plotColumn.Children.Add(_plotFrame);
        _plotColumn.Children.Add(_summary);
        _footer.Child = _footerStack;
        _footer.BorderThickness = new Thickness(1);
        _footer.CornerRadius = (CornerRadius)Application.Current.Resources["ControlCornerRadius"];
        _footer.Padding = new Thickness(12);
        _root.ColumnSpacing = 24;
        _root.RowSpacing = StackedRowGap;
        _root.Children.Add(_plotColumn);
        _root.Children.Add(_footer);
        _root.Children.Add(_side);
        Content = _root;

        SizeChanged += (_, e) => Reflow(e.NewSize.Width);
        ActualThemeChanged += (_, _) => ApplyBrushes();
        Loaded += (_, _) =>
        {
            AttachViewport();
            ApplyBrushes(); Reflow(ActualWidth); Redraw(); SyncFields();
        };
        Unloaded += (_, _) => DetachViewport();
    }

    public static readonly DependencyProperty X1Property = DependencyProperty.Register(
        nameof(X1), typeof(double), typeof(CurveEditor), new PropertyMetadata(0.42, OnPointChanged));
    public static readonly DependencyProperty Y1Property = DependencyProperty.Register(
        nameof(Y1), typeof(double), typeof(CurveEditor), new PropertyMetadata(0.0, OnPointChanged));
    public static readonly DependencyProperty X2Property = DependencyProperty.Register(
        nameof(X2), typeof(double), typeof(CurveEditor), new PropertyMetadata(0.58, OnPointChanged));
    public static readonly DependencyProperty Y2Property = DependencyProperty.Register(
        nameof(Y2), typeof(double), typeof(CurveEditor), new PropertyMetadata(1.0, OnPointChanged));

    public double X1 { get => (double)GetValue(X1Property); set => SetValue(X1Property, value); }
    public double Y1 { get => (double)GetValue(Y1Property); set => SetValue(Y1Property, value); }
    public double X2 { get => (double)GetValue(X2Property); set => SetValue(X2Property, value); }
    public double Y2 { get => (double)GetValue(Y2Property); set => SetValue(Y2Property, value); }

    public CurvePoints Points
    {
        get => new(X1, Y1, X2, Y2);
        set
        {
            _syncing = true;
            try
            {
                X1 = value.X1; Y1 = value.Y1; X2 = value.X2; Y2 = value.Y2;
            }
            finally { _syncing = false; }
            Redraw();
            SyncFields();
        }
    }

    public static readonly DependencyProperty FrameProperty = DependencyProperty.Register(
        nameof(Frame), typeof(CurveFrame), typeof(CurveEditor),
        new PropertyMetadata(CurveFrame.Unit, (d, _) => ((CurveEditor)d).OnFrameChanged()));

    public CurveFrame Frame
    {
        get => (CurveFrame?)GetValue(FrameProperty) ?? CurveFrame.Unit;
        set => SetValue(FrameProperty, value);
    }

    public static readonly DependencyProperty FloorProperty = DependencyProperty.Register(
        nameof(Floor), typeof(double?), typeof(CurveEditor),
        new PropertyMetadata(null, (d, _) => ((CurveEditor)d).Redraw()));

    public double? Floor
    {
        get => (double?)GetValue(FloorProperty);
        set => SetValue(FloorProperty, value);
    }

    public static readonly DependencyProperty AllowOutsideProperty = DependencyProperty.Register(
        nameof(AllowOutside), typeof(bool), typeof(CurveEditor),
        new PropertyMetadata(false, (d, _) => ((CurveEditor)d).ApplyFieldBounds()));

    public bool AllowOutside
    {
        get => (bool)GetValue(AllowOutsideProperty);
        set => SetValue(AllowOutsideProperty, value);
    }

    public static readonly DependencyProperty XAxisLegendProperty = DependencyProperty.Register(
        nameof(XAxisLegend), typeof(string), typeof(CurveEditor),
        new PropertyMetadata(null, (d, _) => ((CurveEditor)d).ApplyAxisLegend()));
    public static readonly DependencyProperty YAxisLegendProperty = DependencyProperty.Register(
        nameof(YAxisLegend), typeof(string), typeof(CurveEditor),
        new PropertyMetadata(null, (d, _) => ((CurveEditor)d).ApplyAxisLegend()));

    public string? XAxisLegend
    {
        get => (string?)GetValue(XAxisLegendProperty);
        set => SetValue(XAxisLegendProperty, value);
    }

    public string? YAxisLegend
    {
        get => (string?)GetValue(YAxisLegendProperty);
        set => SetValue(YAxisLegendProperty, value);
    }

    private double _wideHeight = CompactPlotHeight;

    public double WideHeight
    {
        get => _wideHeight;
        set
        {
            _wideHeight = value;
            ApplyPlotHeight();
        }
    }

    private double _viewportShare;
    private ScrollViewer? _viewport;

    public double ViewportShare
    {
        get => _viewportShare;
        set
        {
            _viewportShare = value;
            if (IsLoaded) AttachViewport();
            ApplyPlotHeight();
        }
    }

    public Panel Legend => _legend;

    public Panel LegendAfter => _legendAfter;

    public Panel LegendTrailing => _trailing;

    public UIElement? PlotFooter
    {
        get => _footerContent;
        set
        {
            if (_footerContent is not null) _footerStack.Children.Remove(_footerContent);
            _footerContent = value;
            if (value is not null) _footerStack.Children.Insert(0, value);
            Reflow(ActualWidth);
        }
    }

    public string? Summary
    {
        get => _summary.Text;
        set
        {
            _summary.Text = value ?? string.Empty;
            _summary.Visibility = Shown(!string.IsNullOrWhiteSpace(value));
        }
    }

    public static FrameworkElement LabelledField(string caption, FrameworkElement field)
    {
        field.Width = FieldWidth;
        AutomationProperties.SetName(field, caption);
        var stack = new StackPanel { Spacing = 4 };
        stack.Children.Add(new TextBlock
        {
            Text = caption,
            Style = Application.Current.Resources["CaptionTextBlockStyle"] as Style,
            TextTrimming = TextTrimming.CharacterEllipsis,
        });
        stack.Children.Add(field);
        return stack;
    }

    public static Grid FieldGrid(IReadOnlyList<FrameworkElement> fields)
    {
        var grid = new Grid { ColumnSpacing = FieldColumnGap, RowSpacing = FieldRowGap };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(FieldWidth) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(FieldWidth) });
        for (int i = 0; i < fields.Count; i++)
        {
            if (i % 2 == 0) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(fields[i], i / 2);
            Grid.SetColumn(fields[i], i % 2);
            grid.Children.Add(fields[i]);
        }
        return grid;
    }

    private static void OnPointChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var self = (CurveEditor)d;
        if (self._syncing) return;
        self.Redraw();
        self.SyncFields();
    }

    private void OnFrameChanged()
    {
        bool axes = Frame.Axes;
        _plotFrame.Width = axes ? double.NaN : SquareSide;
        _plotFrame.HorizontalAlignment = axes ? HorizontalAlignment.Stretch : HorizontalAlignment.Left;
        _guideStart.Visibility = axes ? Visibility.Visible : Visibility.Collapsed;
        _guideEnd.Visibility = axes ? Visibility.Visible : Visibility.Collapsed;
        ApplyPlotHeight();
        Reflow(ActualWidth);
        Redraw();
    }

    private void ApplyPlotHeight()
    {
        if (!Frame.Axes)
        {
            _plotFrame.Height = SquareSide;
            return;
        }
        double height = WideHeight;
        if (_viewportShare > 0 && _viewport is { ViewportHeight: > 0 } viewport)
            height = Math.Clamp(viewport.ViewportHeight * _viewportShare, MinShareHeight, MaxShareHeight);
        if (_plotFrame.Height != height) _plotFrame.Height = height;
    }

    private void AttachViewport()
    {
        DetachViewport();
        if (_viewportShare <= 0) return;
        DependencyObject? node = VisualTreeHelper.GetParent(this);
        while (node is not null and not ScrollViewer) node = VisualTreeHelper.GetParent(node);
        _viewport = node as ScrollViewer;
        if (_viewport is not null) _viewport.SizeChanged += OnViewportSizeChanged;
        ApplyPlotHeight();
    }

    private void DetachViewport()
    {
        if (_viewport is not null) _viewport.SizeChanged -= OnViewportSizeChanged;
        _viewport = null;
    }

    private void OnViewportSizeChanged(object sender, SizeChangedEventArgs e) => ApplyPlotHeight();

    private void ApplyAxisLegend()
    {
        bool hasX = !string.IsNullOrWhiteSpace(XAxisLegend);
        bool hasY = !string.IsNullOrWhiteSpace(YAxisLegend);
        _xLegendName.Text = XAxisLegend ?? string.Empty;
        _yLegendName.Text = YAxisLegend ?? string.Empty;
        _xLegendItem.Visibility = hasX ? Visibility.Visible : Visibility.Collapsed;
        _yLegendItem.Visibility = hasY ? Visibility.Visible : Visibility.Collapsed;
        _axisLegend.Visibility = hasX || hasY ? Visibility.Visible : Visibility.Collapsed;
        Reflow(ActualWidth);
    }

    private FrameworkElement BuildLegendItem(string axis, TextBlock name)
    {
        Style? caption = Application.Current.Resources["CaptionTextBlockStyle"] as Style;
        name.Style = caption;
        name.TextWrapping = TextWrapping.WrapWholeWords;
        var letter = new TextBlock { Text = axis, Style = caption };
        _legendLetters.Add(letter);
        var stack = new StackPanel { Spacing = 2 };
        stack.Children.Add(letter);
        stack.Children.Add(name);
        return stack;
    }

    private (bool Axes, bool Stack, bool Footer, bool Legend, bool After, bool Trailing) _layout;
    private bool _laidOut;
    private Panel _afterHost = null!;

    private void Reflow(double width)
    {
        _legend.Visibility = Shown(_legend.Children.Count > 0);
        _legendAfter.Visibility = Shown(_legendAfter.Children.Count > 0);
        _trailing.Visibility = Shown(_trailing.Children.Count > 0);
        _footer.Visibility = Shown(_footerContent is not null);

        bool axes = Frame.Axes;
        bool footer = _footerContent is not null;
        bool stack = axes
            ? width > 0 && PlotColumnWidth + _root.ColumnSpacing + SideWidth() > width
            : width > 0 && width < StackBelowWidth + (_axisLegend.Visibility == Visibility.Visible ? AxisLegendWidth + 24 : 0);

        _plotColumn.HorizontalAlignment = HorizontalAlignment.Left;
        _plotColumn.Width = axes ? (width > 0 ? Math.Min(width, PlotColumnWidth) : PlotColumnWidth) : double.NaN;

        var layout = (axes, stack, footer, _legend.Children.Count > 0, _legendAfter.Children.Count > 0, _trailing.Children.Count > 0);
        if (_laidOut && layout == _layout) return;
        _layout = layout;
        _laidOut = true;

        Panel afterHost = axes && footer ? _footerStack : _side;
        if (!ReferenceEquals(_afterHost, afterHost))
        {
            _afterHost.Children.Remove(_legendAfter);
            afterHost.Children.Add(_legendAfter);
            _afterHost = afterHost;
        }

        _root.RowDefinitions.Clear();
        _root.ColumnDefinitions.Clear();
        if (axes)
        {
            _root.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            if (!stack) _root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            int span = stack ? 1 : 2;
            int row = 0;
            Place(_root, _plotColumn, row, 0);
            if (stack) { row++; Place(_root, _side, row, 0); }
            else Place(_root, _side, row, 1);
            row++;
            if (footer) Place(_root, _footer, row++, 0, span);
            for (int i = 0; i < row; i++) _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        }
        else
        {
            _root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _root.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            int row = 0;
            Place(_root, _plotColumn, row++, 0, stack ? 2 : 1);
            if (footer) Place(_root, _footer, row++, 0, stack ? 2 : 1);
            if (stack) Place(_root, _side, row++, 0, 2);
            else { Place(_root, _side, 0, 1); Grid.SetRowSpan(_side, row); }
            for (int i = 0; i < row; i++) _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        }
        _side.VerticalAlignment = VerticalAlignment.Top;
        LayoutLegend(horizontal: false, stretch: false);
    }

    private void LayoutLegend(bool horizontal, bool stretch)
    {
        _side.RowDefinitions.Clear();
        _side.ColumnDefinitions.Clear();
        var blocks = new List<FrameworkElement>();
        foreach (FrameworkElement block in new FrameworkElement[] { _legend, _pointsRow, _legendAfter })
            if (block.Visibility == Visibility.Visible && (!ReferenceEquals(block, _legendAfter) || ReferenceEquals(_afterHost, _side))) blocks.Add(block);
        bool trailing = _trailing.Visibility == Visibility.Visible;

        if (horizontal)
        {
            _side.ColumnSpacing = BlockColumnGap;
            _side.RowSpacing = 0;
            _side.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            int column = 0;
            foreach (FrameworkElement block in blocks)
            {
                _side.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                Place(_side, block, 0, column++);
            }
            if (trailing)
            {
                _side.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                _side.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                Place(_side, _trailing, 0, column + 1);
                _trailing.HorizontalAlignment = HorizontalAlignment.Right;
            }
            return;
        }

        _side.ColumnSpacing = 0;
        _side.RowSpacing = stretch ? BlockRowGap : 12;
        _side.ColumnDefinitions.Add(new ColumnDefinition
        {
            Width = stretch ? new GridLength(1, GridUnitType.Star) : GridLength.Auto,
        });
        int r = 0;
        foreach (FrameworkElement block in blocks)
        {
            _side.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Place(_side, block, r++, 0);
        }
        if (trailing)
        {
            _side.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Place(_side, _trailing, r, 0);
            _trailing.HorizontalAlignment = stretch ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        }
    }

    private double SideWidth()
    {
        double widest = 0;
        foreach (FrameworkElement block in new FrameworkElement[] { _legend, _pointsRow, _trailing })
        {
            if (block.Visibility != Visibility.Visible) continue;
            block.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            widest = Math.Max(widest, block.DesiredSize.Width);
        }
        return widest;
    }

    private static void Place(Grid grid, FrameworkElement element, int row, int column, int columnSpan = 1)
    {
        Grid.SetRow(element, row);
        Grid.SetColumn(element, column);
        Grid.SetColumnSpan(element, columnSpan);
        Grid.SetRowSpan(element, 1);
    }

    private static Visibility Shown(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;

    private void BuildFieldGrid()
    {
        _fields.Children.Add(FieldGrid(
        [
            LabelledField("x1", _x1Box),
            LabelledField("y1", _y1Box),
            LabelledField("x2", _x2Box),
            LabelledField("y2", _y2Box),
        ]));
    }

    private NumberBox BuildField()
    {
        var box = new NumberBox
        {
            Minimum = 0,
            Maximum = 1,
            SmallChange = 0.01,
            LargeChange = 0.1,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact,
            ValidationMode = NumberBoxValidationMode.InvalidInputOverwritten,
            NumberFormatter = new DecimalFormatter
            {
                IntegerDigits = 1,
                FractionDigits = 2,
                IsGrouped = false,
                NumberRounder = new IncrementNumberRounder
                {
                    Increment = 0.01,
                    RoundingAlgorithm = RoundingAlgorithm.RoundHalfUp,
                },
            },
        };
        box.ValueChanged += (_, _) => OnFieldCommitted();
        return box;
    }

    private void ApplyFieldBounds()
    {
        double min = AllowOutside ? -Outside : 0;
        double max = AllowOutside ? 1 + Outside : 1;
        _y1Box.Minimum = min; _y1Box.Maximum = max;
        _y2Box.Minimum = min; _y2Box.Maximum = max;
    }

    private void SyncFields()
    {
        if (_x1Box is null) return;
        _syncing = true;
        try
        {
            Set(_x1Box, X1); Set(_y1Box, Y1); Set(_x2Box, X2); Set(_y2Box, Y2);
        }
        finally { _syncing = false; }

        static void Set(NumberBox box, double value)
        {
            if (double.IsNaN(value)) return;
            if (box.Value != value) box.Value = value;
        }
    }

    private void OnFieldCommitted()
    {
        if (_syncing) return;
        if (double.IsNaN(_x1Box.Value) || double.IsNaN(_y1Box.Value) ||
            double.IsNaN(_x2Box.Value) || double.IsNaN(_y2Box.Value)) return;
        Commit(Snap(_x1Box.Value), Snap(_y1Box.Value), Snap(_x2Box.Value), Snap(_y2Box.Value));
    }

    private Thumb BuildHandle(bool first)
    {
        var thumb = new Thumb
        {
            Width = HandleSize,
            Height = HandleSize,
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            IsTabStop = true,
            UseSystemFocusVisuals = true,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(
            thumb, Loc.Format("CurveEditor_ControlPoint_Format", first ? 1 : 2));

        const string template =
            "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
            "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Thumb'>" +
            "<Grid Background='Transparent'><Ellipse Width='14' Height='14' HorizontalAlignment='Center' VerticalAlignment='Center' " +
            "Fill='{ThemeResource AccentFillColorDefaultBrush}' Stroke='{ThemeResource SolidBackgroundFillColorBaseBrush}' StrokeThickness='2' />" +
            "</Grid></ControlTemplate>";
        thumb.Template = (ControlTemplate)XamlReader.Load(template);

        thumb.DragStarted += (_, _) =>
        {
            _dragging = true;
            _dragX1 = X1; _dragY1 = Y1; _dragX2 = X2; _dragY2 = Y2;
            _dragPixel = Geometry().FromUnit(first ? X1 : X2, first ? Y1 : Y2);
        };
        thumb.DragDelta += (_, e) => OnHandleDragDelta(first, e);
        thumb.DragCompleted += (_, _) =>
        {
            _dragging = false;
            Commit(_dragX1, _dragY1, _dragX2, _dragY2);
        };
        thumb.KeyDown += (_, e) => OnHandleKeyDown(first, e);
        return thumb;
    }

    private void OnHandleDragDelta(bool first, DragDeltaEventArgs e)
    {
        PlotRect g = Geometry();
        if (!g.Valid) return;

        _dragPixel = new Point(_dragPixel.X + e.HorizontalChange, _dragPixel.Y + e.VerticalChange);
        (double nu, double nv) = g.ToUnit(_dragPixel);
        nu = Snap(Math.Clamp(nu, 0, 1));
        nv = Snap(ClampY(nv));
        if (first) { _dragX1 = nu; _dragY1 = nv; } else { _dragX2 = nu; _dragY2 = nv; }
        Redraw();
    }

    private void OnHandleKeyDown(bool first, KeyRoutedEventArgs e)
    {
        bool shift = (InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Shift)
                      & Windows.UI.Core.CoreVirtualKeyStates.Down) != 0;
        double step = shift ? 0.1 : 0.01;
        double dx = 0, dy = 0;
        switch (e.Key)
        {
            case VirtualKey.Left: dx = -step; break;
            case VirtualKey.Right: dx = step; break;
            case VirtualKey.Up: dy = step; break;
            case VirtualKey.Down: dy = -step; break;
            default: return;
        }
        e.Handled = true;
        double x1 = X1, y1 = Y1, x2 = X2, y2 = Y2;
        if (first) { x1 = Snap(Math.Clamp(x1 + dx, 0, 1)); y1 = Snap(ClampY(y1 + dy)); }
        else { x2 = Snap(Math.Clamp(x2 + dx, 0, 1)); y2 = Snap(ClampY(y2 + dy)); }
        Commit(x1, y1, x2, y2);
    }

    private void Commit(double x1, double y1, double x2, double y2)
    {
        bool changed = x1 != X1 || y1 != Y1 || x2 != X2 || y2 != Y2;
        _syncing = true;
        try { X1 = x1; Y1 = y1; X2 = x2; Y2 = y2; }
        finally { _syncing = false; }
        Redraw();
        SyncFields();
        if (changed) PointsCommitted?.Invoke(this, EventArgs.Empty);
    }

    private double ClampY(double v) => AllowOutside ? Math.Clamp(v, -Outside, 1 + Outside) : Math.Clamp(v, 0, 1);

    private static double Snap(double v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);

    private readonly struct PlotRect
    {
        public readonly bool Valid;
        public readonly double Left, Right, Top, Bottom;
        public readonly double XMax, YMax;
        public readonly CurveFrame Frame;

        public PlotRect(double w, double h, CurveFrame frame)
        {
            Frame = frame;
            bool axes = frame.Axes;
            Left = axes ? GutterLeft : Pad;
            Right = w - (axes ? PadRight : Pad);
            Top = axes ? PadTop : Pad;
            Bottom = h - (axes ? GutterBottom : Pad);
            XMax = frame.XMax > 0 ? frame.XMax : 1;
            YMax = frame.YMax > 0 ? frame.YMax : 1;
            Valid = w > 0 && h > 0 && Right - Left >= 20 && Bottom - Top >= 20;
        }

        public double MapX(double x) => Left + (x / XMax) * (Right - Left);
        public double MapY(double y) => Bottom - (y / YMax) * (Bottom - Top);

        public Point FromUnit(double u, double v) => new(MapX(Frame.DataX(u)), MapY(Frame.DataY(v)));

        public (double U, double V) ToUnit(Point p)
        {
            (double x, double y) = ToData(p);
            return (Frame.UnitU(x), Frame.UnitV(y));
        }

        public (double X, double Y) ToData(Point p)
            => ((p.X - Left) / (Right - Left) * XMax, (Bottom - p.Y) / (Bottom - Top) * YMax);
    }

    private CurveFrame DrawnFrame => _frameDrag ?? Frame;

    private PlotRect Geometry() => new(_plot.ActualWidth, _plot.ActualHeight, DrawnFrame);

    private void Redraw()
    {
        PlotRect g = Geometry();
        if (!g.Valid) return;

        double x1 = _dragging ? _dragX1 : X1, y1 = _dragging ? _dragY1 : Y1;
        double x2 = _dragging ? _dragX2 : X2, y2 = _dragging ? _dragY2 : Y2;
        var curve = new CubicBezier(x1, y1, x2, y2);

        Point p0 = g.FromUnit(0, 0), p3 = g.FromUnit(1, 1);
        SetLine(_reference, p0, p3);

        _curve.Points.Clear();
        for (int i = 0; i <= SampleCount; i++)
        {
            double x = (double)i / SampleCount * g.XMax;
            double y = g.Frame.Sample(curve, x);
            _curve.Points.Add(new Point(g.MapX(x), g.MapY(y)));
        }

        Point h1 = g.FromUnit(x1, y1), h2 = g.FromUnit(x2, y2);
        SetLine(_stem1, p0, h1);
        SetLine(_stem2, p3, h2);
        Canvas.SetLeft(_handle1, h1.X - HandleRadius);
        Canvas.SetTop(_handle1, h1.Y - HandleRadius);
        Canvas.SetLeft(_handle2, h2.X - HandleRadius);
        Canvas.SetTop(_handle2, h2.Y - HandleRadius);
        PlaceEndpoints(g, p0, p3);

        if (Floor is double floor)
        {
            double fy = g.MapY(floor);
            SetLine(_floor, new Point(g.Left, fy), new Point(g.Right, fy));
            _floor.Visibility = Visibility.Visible;
        }
        else
        {
            _floor.Visibility = Visibility.Collapsed;
        }

        foreach (FrameworkElement ruler in _rulers) _plot.Children.Remove(ruler);
        _rulers.Clear();
        if (g.Frame.Axes)
        {
            double gx0 = g.MapX(g.Frame.OriginX), gx1 = g.MapX(g.Frame.EndX);
            SetLine(_guideStart, new Point(gx0, g.Top), new Point(gx0, g.Bottom));
            SetLine(_guideEnd, new Point(gx1, g.Top), new Point(gx1, g.Bottom));
            DrawRulers(g);
        }
    }

    private void DrawRulers(PlotRect g)
    {
        Brush grid = Brush("DividerStrokeColorDefaultBrush");
        Style? caption = Application.Current.Resources["CaptionTextBlockStyle"] as Style;
        Brush text = Brush("TextFillColorTertiaryBrush");

        double yStep = NiceStep(g.YMax, 4);
        for (double v = 0; yStep > 0 && v <= g.YMax + yStep * 1e-3; v += yStep)
        {
            double y = g.MapY(v);
            var line = new Line { X1 = g.Left, Y1 = y, X2 = g.Right, Y2 = y, Stroke = grid, StrokeThickness = 1, Opacity = 0.5 };
            AddRuler(line);
            var label = new TextBlock
            {
                Text = $"{v:0.#} {g.Frame.YUnit}".TrimEnd(),
                Style = caption,
                Foreground = text,
                FontSize = 11,
                TextAlignment = TextAlignment.Left,
                Width = GutterLeft - 4,
            };
            Canvas.SetLeft(label, 0);
            Canvas.SetTop(label, y - 8);
            AddRuler(label);
        }

        double xStep = NiceStep(g.XMax, 5);
        for (double v = 0; xStep > 0 && v <= g.XMax + xStep * 1e-3; v += xStep)
        {
            double x = g.MapX(v);
            var tick = new Line { X1 = x, Y1 = g.Bottom, X2 = x, Y2 = g.Bottom + 4, Stroke = grid, StrokeThickness = 1, Opacity = 0.5 };
            AddRuler(tick);
            var label = new TextBlock
            {
                Text = $"{v:0} {g.Frame.XUnit}".TrimEnd(),
                Style = caption,
                Foreground = text,
                FontSize = 11,
                TextAlignment = TextAlignment.Center,
                Width = 48,
            };
            Canvas.SetLeft(label, x - 24);
            Canvas.SetTop(label, g.Bottom + 6);
            AddRuler(label);
        }
    }

    private void AddRuler(FrameworkElement element)
    {
        _plot.Children.Insert(0, element);
        _rulers.Add(element);
    }

    private static double NiceStep(double range, int targetTicks) => AxisTicks.NiceStep(range, targetTicks);

    private static void SetLine(Line line, Point a, Point b)
    {
        line.X1 = a.X; line.Y1 = a.Y; line.X2 = b.X; line.Y2 = b.Y;
    }

    private void ApplyBrushes()
    {
        _curve.Stroke = Brush("AccentFillColorDefaultBrush");
        _stem1.Stroke = Brush("AccentFillColorDefaultBrush");
        _stem2.Stroke = Brush("AccentFillColorDefaultBrush");
        _reference.Stroke = Brush("DividerStrokeColorDefaultBrush");
        _guideStart.Stroke = Brush("DividerStrokeColorDefaultBrush");
        _guideEnd.Stroke = Brush("DividerStrokeColorDefaultBrush");
        _floor.Stroke = Brush("SystemFillColorCautionBrush");
        _summary.Foreground = Brush("TextFillColorSecondaryBrush");
        _footer.Background = Brush("LayerFillColorDefaultBrush");
        _footer.BorderBrush = Brush("CardStrokeColorDefaultBrush");
        _xLegendName.Foreground = Brush("TextFillColorSecondaryBrush");
        _yLegendName.Foreground = Brush("TextFillColorSecondaryBrush");
        foreach (TextBlock letter in _legendLetters) letter.Foreground = Brush("TextFillColorTertiaryBrush");
        Redraw();
    }

    private static Brush Brush(string key) => (Brush)Application.Current.Resources[key];
}
