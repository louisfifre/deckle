using System.Numerics;
using Deckle.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Hosting;

namespace Deckle.App;

public sealed partial class TranscribeRewriteWindow
{
    private HudComposition.ProcessingStroke? _outline;
    private ProcessingVariant? _outlineVariant;

    private void ShowOutline(ProcessingVariant variant)
    {
        _outlineVariant = variant;
        if (_outline is not null)
        {
            _outline.ApplyVariant(variant, IsDark);
            return;
        }
        BuildOutline(variant);
    }

    private void HideOutline()
    {
        _outlineVariant = null;
        DisposeOutline();
    }

    private void RebuildOutlineForSize()
    {
        if (_outlineVariant is not { } variant) return;
        DisposeOutline();
        BuildOutline(variant);
    }

    private void BuildOutline(ProcessingVariant variant)
    {
        float w = (float)OutlineHost.ActualWidth;
        float h = (float)OutlineHost.ActualHeight;
        if (w <= 0f || h <= 0f) return;

        var compositor = ElementCompositionPreview.GetElementVisual(OutlineHost).Compositor;
        bool animations = new Windows.UI.ViewManagement.UISettings().AnimationsEnabled;
        _outline = HudComposition.CreateProcessingStroke(
            compositor, new Vector2(w, h), IsDark, new HudComposition.ConicArcStrokeConfig(), animations);
        float radius = (float)Editor.CornerRadius.TopLeft;
        var clipShape = compositor.CreateRoundedRectangleGeometry();
        clipShape.Size = new Vector2(w, h);
        clipShape.CornerRadius = new Vector2(radius, radius);
        _outline.Visual.Clip = compositor.CreateGeometricClip(clipShape);
        ElementCompositionPreview.SetElementChildVisual(OutlineHost, _outline.Visual);
        _outline.ApplyVariant(variant, IsDark);
    }

    private void DisposeOutline()
    {
        if (_outline is null) return;
        ElementCompositionPreview.SetElementChildVisual(OutlineHost, null);
        _outline.Dispose();
        _outline = null;
    }

    private bool IsDark => RootGrid.ActualTheme == ElementTheme.Dark;
}
