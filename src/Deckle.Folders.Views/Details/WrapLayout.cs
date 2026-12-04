using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace Deckle.Folders.Views;

// Lays an ItemsRepeater's items one after the other, each at its own width, and
// starts a line when the next does not fit: the labels of a property side by
// side, on as few lines as they need (spec, Looking at files 11). Windows App
// SDK's layouts either stack the items or give them all the width of the widest
// (UniformGridLayout), which spreads "sample" and "documentary" across cells
// sized for the longer one.
internal sealed class WrapLayout : NonVirtualizingLayout
{
    public double ColumnSpacing { get; set; }

    public double RowSpacing { get; set; }

    protected override Size MeasureOverride(NonVirtualizingLayoutContext context, Size available)
    {
        double lineWidth = 0, lineHeight = 0, width = 0, height = 0;
        foreach (var child in context.Children)
        {
            child.Measure(new Size(available.Width, double.PositiveInfinity));
            Size size = child.DesiredSize;

            // An item that does not fit after the others starts a new line,
            // unless it is the first of its line (one wider than the row
            // cannot do better).
            if (lineWidth > 0 && lineWidth + ColumnSpacing + size.Width > available.Width)
            {
                width = Math.Max(width, lineWidth);
                height += lineHeight + RowSpacing;
                lineWidth = 0;
                lineHeight = 0;
            }

            lineWidth += (lineWidth > 0 ? ColumnSpacing : 0) + size.Width;
            lineHeight = Math.Max(lineHeight, size.Height);
        }

        width = Math.Max(width, lineWidth);
        height += lineHeight;
        return new Size(double.IsInfinity(available.Width) ? width : Math.Min(width, available.Width), height);
    }

    protected override Size ArrangeOverride(NonVirtualizingLayoutContext context, Size finalSize)
    {
        double x = 0, y = 0, lineHeight = 0;
        foreach (var child in context.Children)
        {
            Size size = child.DesiredSize;
            if (x > 0 && x + ColumnSpacing + size.Width > finalSize.Width)
            {
                y += lineHeight + RowSpacing;
                x = 0;
                lineHeight = 0;
            }

            if (x > 0) x += ColumnSpacing;
            child.Arrange(new Rect(x, y, size.Width, size.Height));
            x += size.Width;
            lineHeight = Math.Max(lineHeight, size.Height);
        }
        return finalSize;
    }
}
