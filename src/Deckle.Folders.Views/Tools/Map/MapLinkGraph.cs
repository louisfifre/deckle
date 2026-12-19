using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Deckle.FolderMap;

namespace Deckle.Folders.Views;

internal sealed partial class MapLinkGraph : Grid
{
    private const double NodeGap = 6;
    private const double ArrowLength = 7;
    private const double ArrowHalfWidth = 3.5;

    private readonly MapNeighbourhood _around;
    private readonly Canvas _canvas = new();
    private readonly Func<MapItem, MenuFlyout?>? _menuOf;
    private readonly Func<MapItem, string?>? _kindsOf;
    private double _drawnFor = -1;

    private sealed record Link(Border Node, List<UIElement> Edge);

    private const double DimmedOpacity = 0.3;
    private Border? _middle;
    private readonly List<Link> _links = [];

    public MapLinkGraph(MapNeighbourhood around, Func<MapItem, MenuFlyout?>? menuOf = null,
        Func<MapItem, string?>? kindsOf = null)
    {
        _around = around;
        _menuOf = menuOf;
        _kindsOf = kindsOf;
        Height = 288;
        Children.Add(_canvas);
        AutomationProperties.SetName(this, FoldersText.Format("Map_Graph_Name_Format", around.Centre.Name));
        SizeChanged += OnSizeChanged;
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        double side = e.NewSize.Width;
        if (side <= 0) return;
        if (Math.Abs(Height - side) > 0.5) Height = side;
        if (Math.Abs(_drawnFor - side) > 0.5) Draw(side);
    }

    private void Draw(double side)
    {
        _drawnFor = side;
        _canvas.Children.Clear();
        _links.Clear();
        var centre = new Point(side / 2, side / 2);

        Border middle = Node(_around.Centre, side * 0.6, isCentre: true);
        _middle = middle;
        Rect middleBox = Place(middle, centre, side);

        (double X, double Y)[] slots = Slots(_around.Shown.Count);
        var edges = new List<UIElement>();
        var hits = new List<UIElement>();
        var nodes = new List<UIElement> { middle };
        for (int i = 0; i < _around.Shown.Count; i++)
        {
            MapNeighbour neighbour = _around.Shown[i];
            Border node = Node(neighbour.Item, side * 0.46, isCentre: false);
            Rect box = Place(node, new Point(centre.X + slots[i].X * side, centre.Y + slots[i].Y * side), side);
            nodes.Add(node);
            List<UIElement> link = [.. Edge(middleBox, box, neighbour.Direction)];
            edges.AddRange(link);
            hits.Add(HitLine(middleBox, box, neighbour));
            _links.Add(new Link(node, link));
        }

        if (_around.Hidden > 0)
        {
            var more = new TextBlock
            {
                Text = FoldersText.Format("Map_Graph_More_Format", _around.Hidden),
                Style = Resource<Style>("CaptionTextBlockStyle"),
                Foreground = Resource<Brush>("TextFillColorSecondaryBrush"),
            };
            AutomationProperties.SetName(more, FoldersText.Format("Map_Graph_More_Name_Format", _around.Hidden));
            Rect box = Place(more, new Point(centre.X, centre.Y + Reach * side), side);
            Point from = Border(middleBox, Mid(box));
            Point to = Border(box, Mid(middleBox));
            edges.Add(new Line
            {
                X1 = from.X, Y1 = from.Y, X2 = to.X, Y2 = to.Y,
                Stroke = Resource<Brush>("ControlStrongStrokeColorDisabledBrush"),
                StrokeThickness = 1,
                StrokeDashArray = [2, 2],
            });
            nodes.Add(more);
        }

        _canvas.Children.Clear();
        foreach (UIElement edge in edges) _canvas.Children.Add(edge);
        foreach (UIElement hit in hits) _canvas.Children.Add(hit);
        foreach (UIElement node in nodes) _canvas.Children.Add(node);
    }

    private const double Reach = 0.32;
    private const double Aside = 0.26;

    private static (double X, double Y)[] Slots(int count) => count switch
    {
        0 => [],
        1 => [(0, -Reach)],
        2 => [(0, -Reach), (0, Reach)],
        3 => [(0, -Reach), (Aside, Reach), (-Aside, Reach)],
        _ => [(-Aside, -Reach), (Aside, -Reach), (Aside, Reach), (-Aside, Reach)],
    };

    private Border Node(MapItem item, double maxWidth, bool isCentre)
    {
        var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        content.Children.Add(new FontIcon
        {
            Glyph = MapKindText.Glyph(item.Kind),
            FontSize = 12,
            Foreground = Resource<Brush>("TextFillColorSecondaryBrush"),
            VerticalAlignment = VerticalAlignment.Center,
        });
        content.Children.Add(new TextBlock
        {
            Text = item.Name,
            Style = Resource<Style>("CaptionTextBlockStyle"),
            FontWeight = isCentre ? FontWeights.SemiBold : FontWeights.Normal,
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextWrapping = TextWrapping.NoWrap,
            MaxWidth = maxWidth - 40,
            VerticalAlignment = VerticalAlignment.Center,
        });
        var node = new Border
        {
            Padding = new Thickness(8, 4, 8, 4),
            CornerRadius = Resource<CornerRadius>("ControlCornerRadius"),
            BorderThickness = new Thickness(1),
            Background = Resource<Brush>(isCentre ? "SubtleFillColorSecondaryBrush" : "CardBackgroundFillColorDefaultBrush"),
            BorderBrush = Resource<Brush>(isCentre ? "ControlStrongStrokeColorDefaultBrush" : "CardStrokeColorDefaultBrush"),
            Child = content,
        };
        ToolTipService.SetToolTip(node, MapKindText.Place(item));
        node.Tag = item;
        node.ContextRequested += OnNodeContextRequested;
        node.PointerEntered += (_, _) => Highlight(node);
        node.PointerExited += (_, _) => Highlight(null);
        node.PointerCanceled += (_, _) => Highlight(null);
        return node;
    }

    private void OnNodeContextRequested(UIElement sender, ContextRequestedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: MapItem item } node || NodeMenu(item) is not { } menu) return;
        if (e.TryGetPosition(node, out Point position))
            menu.ShowAt(node, new FlyoutShowOptions { Position = position });
        else
            menu.ShowAt(node);
        e.Handled = true;
    }

    internal void Highlight(Border? node)
    {
        bool all = node is null || ReferenceEquals(node, _middle);
        foreach (Link link in _links)
        {
            bool lit = node is null || all || ReferenceEquals(link.Node, node);
            double opacity = lit ? 1 : DimmedOpacity;
            link.Node.Opacity = opacity;
            foreach (UIElement part in link.Edge)
            {
                part.Opacity = opacity;
                if (part is Line line) line.StrokeThickness = node is not null && lit ? 2 : 1;
            }
        }
        if (_middle is not null) _middle.Opacity = 1;
    }

    internal IReadOnlyList<(string Name, double Opacity)>? HoverForReview(string? name)
    {
        Border? target = name is null
            ? _middle
            : _links.Select(l => l.Node).FirstOrDefault(n => n.Tag is MapItem i && i.Name == name);
        if (target is null) return null;
        Highlight(target);
        return Nodes();
    }

    internal IReadOnlyList<(string Name, double Opacity)> LeaveForReview()
    {
        Highlight(null);
        return Nodes();
    }

    private List<(string Name, double Opacity)> Nodes() =>
    [
        .. (_middle is null ? [] : new[] { _middle }).Concat(_links.Select(l => l.Node))
            .Select(n => (((MapItem)n.Tag).Name, n.Opacity)),
    ];

    private MenuFlyout? NodeMenu(MapItem item) => _menuOf?.Invoke(item);

    internal MenuFlyout? MenuForReview(string? name) =>
        _canvas.Children.OfType<FrameworkElement>()
            .FirstOrDefault(n => n.Tag is MapItem i && (name is null ? ReferenceEquals(i, _around.Centre) : i.Name == name))?.Tag is MapItem item
            ? NodeMenu(item)
            : null;

    private Rect Place(FrameworkElement element, Point at, double side)
    {
        _canvas.Children.Add(element);
        element.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Size size = element.DesiredSize;
        double left = Math.Clamp(at.X - size.Width / 2, 0, Math.Max(0, side - size.Width));
        double top = Math.Clamp(at.Y - size.Height / 2, 0, Math.Max(0, side - size.Height));
        Canvas.SetLeft(element, left);
        Canvas.SetTop(element, top);
        return new Rect(left, top, size.Width, size.Height);
    }

    private IEnumerable<UIElement> Edge(Rect middle, Rect neighbour, MapLinkDirection direction)
    {
        Point from = Border(middle, Mid(neighbour));
        Point to = Border(neighbour, Mid(middle));
        Brush stroke = Resource<Brush>("TextFillColorTertiaryBrush");
        yield return new Line { X1 = from.X, Y1 = from.Y, X2 = to.X, Y2 = to.Y, Stroke = stroke, StrokeThickness = 1 };
        if (direction is MapLinkDirection.Out or MapLinkDirection.Both) yield return Arrow(from, to, stroke);
        if (direction is MapLinkDirection.In or MapLinkDirection.Both) yield return Arrow(to, from, stroke);
    }

    private string TypeOf(MapNeighbour neighbour) =>
        MapLinkType.Text(neighbour.Direction, _kindsOf?.Invoke(neighbour.Item));

    private Line HitLine(Rect middle, Rect neighbour, MapNeighbour link)
    {
        Point from = Border(middle, Mid(neighbour));
        Point to = Border(neighbour, Mid(middle));
        var line = new Line
        {
            X1 = from.X, Y1 = from.Y, X2 = to.X, Y2 = to.Y,
            Stroke = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            StrokeThickness = HitThickness,
            Tag = link,
        };
        ToolTipService.SetToolTip(line, TypeOf(link));
        return line;
    }

    private const double HitThickness = 12;

    internal IReadOnlyList<(string Name, string? ToolTip)> LineTipsForReview() =>
    [
        .. _canvas.Children.OfType<Line>().Where(l => l.Tag is MapNeighbour)
            .Select(l => (((MapNeighbour)l.Tag).Item.Name, ToolTipService.GetToolTip(l) as string)),
    ];

    private static Polygon Arrow(Point from, Point tip, Brush fill)
    {
        double dx = tip.X - from.X, dy = tip.Y - from.Y;
        double length = Math.Sqrt(dx * dx + dy * dy);
        if (length < 1) return new Polygon();
        double ux = dx / length, uy = dy / length;
        var baseCentre = new Point(tip.X - ux * ArrowLength, tip.Y - uy * ArrowLength);
        return new Polygon
        {
            Points =
            {
                tip,
                new Point(baseCentre.X - uy * ArrowHalfWidth, baseCentre.Y + ux * ArrowHalfWidth),
                new Point(baseCentre.X + uy * ArrowHalfWidth, baseCentre.Y - ux * ArrowHalfWidth),
            },
            Fill = fill,
        };
    }

    private static Point Mid(Rect r) => new(r.X + r.Width / 2, r.Y + r.Height / 2);

    private static Point Border(Rect box, Point towards)
    {
        Point c = Mid(box);
        double dx = towards.X - c.X, dy = towards.Y - c.Y;
        if (Math.Abs(dx) < 0.001 && Math.Abs(dy) < 0.001) return c;
        double hw = box.Width / 2 + NodeGap, hh = box.Height / 2 + NodeGap;
        double scale = Math.Min(
            Math.Abs(dx) < 0.001 ? double.PositiveInfinity : hw / Math.Abs(dx),
            Math.Abs(dy) < 0.001 ? double.PositiveInfinity : hh / Math.Abs(dy));
        return new Point(c.X + dx * scale, c.Y + dy * scale);
    }

    private static T Resource<T>(string key) => (T)Application.Current.Resources[key];
}
