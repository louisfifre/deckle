using System.Numerics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;

namespace Deckle.Browser.Views;

internal static class RoundedClip
{
    public static Action Attach(Border card, FrameworkElement content)
    {
        void OnSize(object sender, SizeChangedEventArgs e) => Apply(card, content);
        card.SizeChanged += OnSize;
        content.SizeChanged += OnSize;
        return () =>
        {
            card.SizeChanged -= OnSize;
            content.SizeChanged -= OnSize;
        };
    }

    private static void Apply(Border card, FrameworkElement content)
    {
        var visual = ElementCompositionPreview.GetElementVisual(content);
        var compositor = visual.Compositor;
        var geometry = compositor.CreateRoundedRectangleGeometry();
        geometry.Size = new Vector2((float)content.ActualWidth, (float)content.ActualHeight);
        float radius = (float)card.CornerRadius.TopLeft;
        geometry.CornerRadius = new Vector2(radius, radius);
        visual.Clip = compositor.CreateGeometricClip(geometry);
    }
}
