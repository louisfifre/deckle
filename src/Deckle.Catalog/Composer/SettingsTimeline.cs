using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;

namespace Deckle.Catalog;

public sealed partial class SettingsTimeline : UserControl
{
    private const double LaneTop = 22;
    private const double LaneHeight = 14;
    private const double MarkOverhang = 4;
    private const double MarkLabelTop = 44;
    private const double TotalHeight = 62;
    private const double BlockGap = 2;
    private const double LabelSpacing = 8;
    private const double StrokeWidth = 1.5;

    private readonly Canvas _canvas = new() { Height = TotalHeight };

    private double _length;
    private IReadOnlyList<TimelineBlock> _blocks = [];
    private IReadOnlyList<TimelineLabel> _values = [];
    private IReadOnlyList<TimelineLabel> _marks = [];

    public SettingsTimeline()
    {
        Content = _canvas;
        _canvas.SizeChanged += (_, _) => Draw();
        ActualThemeChanged += (_, _) => Draw();
    }

    public void Show(
        double length,
        IReadOnlyList<TimelineBlock> blocks,
        IReadOnlyList<TimelineLabel> values,
        IReadOnlyList<TimelineLabel> marks,
        string description)
    {
        _length = length;
        _blocks = blocks;
        _values = values;
        _marks = marks;
        AutomationProperties.SetName(this, description);
        Draw();
    }

    private void Draw()
    {
        _canvas.Children.Clear();
        double width = _canvas.ActualWidth;
        if (width <= 0 || _length <= 0) return;
        double scale = width / _length;

        foreach (TimelineBlock gap in TimelineGeometry.Gaps(_length, _blocks))
        {
            double middle = LaneTop + LaneHeight / 2;
            Line dashes = AddLine("TextFillColorTertiaryBrush", gap.From * scale, middle, gap.To * scale, middle);
            dashes.StrokeDashArray = new DoubleCollection { 2, 3 };
        }

        for (int i = 0; i < _blocks.Count; i++)
        {
            TimelineBlock block = _blocks[i];
            bool touchesNext = i + 1 < _blocks.Count && _blocks[i + 1].From <= block.To;
            var bar = ThemedElement.Create<Rectangle>("Fill", "AccentFillColorDefaultBrush");
            bar.Width = Math.Max(1, (block.To - block.From) * scale - (touchesNext ? BlockGap : 0));
            bar.Height = LaneHeight;
            bar.RadiusX = bar.RadiusY = 3;
            Add(bar, block.From * scale, LaneTop);
        }

        foreach (TimelineLabel mark in _marks)
            AddLine("TextFillColorPrimaryBrush",
                mark.At * scale, LaneTop - MarkOverhang, mark.At * scale, LaneTop + LaneHeight + MarkOverhang);

        AddLabels(_values, 0, "TextFillColorSecondaryBrush", scale, width);
        AddLabels(_marks, MarkLabelTop, "TextFillColorPrimaryBrush", scale, width);
    }

    private Line AddLine(string brushKey, double x1, double y1, double x2, double y2)
    {
        var line = ThemedElement.Create<Line>("Stroke", brushKey);
        line.StrokeThickness = StrokeWidth;
        (line.X1, line.Y1, line.X2, line.Y2) = (x1, y1, x2, y2);
        _canvas.Children.Add(line);
        return line;
    }

    private void AddLabels(IReadOnlyList<TimelineLabel> labels, double top, string brushKey, double scale, double width)
    {
        List<TextBlock> texts = [.. labels.Select(label =>
        {
            var text = ThemedElement.Create<TextBlock>("Foreground", brushKey);
            text.Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"];
            text.TextWrapping = TextWrapping.NoWrap;
            text.Text = label.Text;
            text.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
            return text;
        })];
        double?[] lefts = TimelineGeometry.PlaceLabels(
            [.. labels.Select(label => label.At * scale)], [.. texts.Select(text => text.DesiredSize.Width)], width, LabelSpacing);
        for (int i = 0; i < texts.Count; i++)
            if (lefts[i] is { } left) Add(texts[i], left, top);
    }

    private void Add(FrameworkElement element, double left, double top)
    {
        Canvas.SetLeft(element, left);
        Canvas.SetTop(element, top);
        _canvas.Children.Add(element);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new SettingsTimelineAutomationPeer(this);

    private sealed partial class SettingsTimelineAutomationPeer(SettingsTimeline owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Image;

        protected override string GetClassNameCore() => nameof(SettingsTimeline);

        protected override IList<AutomationPeer> GetChildrenCore() => [];
    }
}
