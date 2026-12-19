using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Hosting;
using Deckle.Audio;
using Deckle.Composition;
using Deckle.Diagnostics;

namespace Deckle.Hud;

public sealed partial class HudChrono
{
    private HudComposition.ProcessingStroke? _processingStroke;
    private ProcessingVariant? _currentVariant;

    private readonly object _strokeSync = new();

    private long _processingStrokeAcquiredTicks;
    private long _processingStrokeHandle;

    private static readonly HudComposition.ConicArcStrokeConfig StrokeConfig = new();

    private float _smoothedLevel;

    private bool _strokeIncidentOpen;
    private int  _strokeFailures;

    public void UpdateAudioLevel(float rms)
    {
        lock (_strokeSync)
        {
            if (_processingStroke is null) return;
            if (_currentVariant != ProcessingVariant.Recording) return;

            float perceptual = AudioLevelMapper.RmsToPerceptualLevel(rms);
            float a = AudioLevelMapper.EmaAlpha;
            _smoothedLevel = _smoothedLevel * a + perceptual * (1f - a);
            _processingStroke.UpdateLevel(_smoothedLevel);
        }
    }

    private void AttachProcessingVisual(ProcessingVariant variant)
    {
        bool isDark = ChronoRoot.ActualTheme == ElementTheme.Dark;

        lock (_strokeSync)
        {
            try
            {
                AttachProcessingVisualLocked(variant, isDark);
                NoteStrokeBuilt();
            }
            catch (System.Exception ex)
            {
                NoteStrokeFailure("attach", variant, ex);
                throw;
            }
        }
    }

    private void AttachProcessingVisualLocked(ProcessingVariant variant, bool isDark)
    {
        var previous = _currentVariant;
        bool crossingBoundary =
            _processingStroke != null &&
            IsRecording(variant) != IsRecording(previous);

        if (crossingBoundary)
        {
            ElementCompositionPreview.SetElementChildVisual(ProcessingSurfaceHost, null);
            int ageMsBoundary = (int)((Stopwatch.GetTimestamp() - _processingStrokeAcquiredTicks)
                                       * 1000L / Stopwatch.Frequency);
            DeckleResourceSource.Log.ResourceReleased(
                "composition-visual", _processingStrokeHandle, ageMsBoundary, "hud-chrono-stroke");
            _processingStroke!.Dispose();
            _processingStroke = null;
        }

        if (_processingStroke == null)
        {
            var compositor = ElementCompositionPreview
                .GetElementVisual(ProcessingSurfaceHost).Compositor;

            float w = (float)ProcessingSurfaceHost.ActualWidth;
            float h = (float)ProcessingSurfaceHost.ActualHeight;
            if (w == 0f || h == 0f) { w = 272f; h = 78f; }
            var size = new Vector2(w, h);

            _processingStroke = variant == ProcessingVariant.Recording
                ? HudComposition.CreateRecordingStroke(compositor, size, isDark, StrokeConfig, _animationsEnabled)
                : HudComposition.CreateProcessingStroke(compositor, size, isDark, StrokeConfig, _animationsEnabled,
                                                        from: crossingBoundary ? previous : null);
            ElementCompositionPreview.SetElementChildVisual(
                ProcessingSurfaceHost, _processingStroke.Visual);

            _processingStrokeHandle = RuntimeHelpers.GetHashCode(_processingStroke.Visual);
            _processingStrokeAcquiredTicks = Stopwatch.GetTimestamp();
            DeckleResourceSource.Log.ResourceAcquired(
                "composition-visual", _processingStrokeHandle, 0, "hud-chrono-stroke");
        }

        if (variant == ProcessingVariant.Recording)
            _smoothedLevel = 0f;

        _currentVariant = variant;

        _processingStroke.ApplyVariant(variant, isDark);
    }

    private void DetachProcessingVisual()
    {
        lock (_strokeSync)
        {
            if (_processingStroke == null) return;

            ElementCompositionPreview.SetElementChildVisual(ProcessingSurfaceHost, null);
            int ageMs = (int)((Stopwatch.GetTimestamp() - _processingStrokeAcquiredTicks)
                               * 1000L / Stopwatch.Frequency);
            DeckleResourceSource.Log.ResourceReleased(
                "composition-visual", _processingStrokeHandle, ageMs, "hud-chrono-stroke");
            _processingStroke.Dispose();
            _processingStroke = null;
            _currentVariant   = null;
        }
    }

    private static bool IsRecording(ProcessingVariant? v)
        => v == ProcessingVariant.Recording;

    private void NoteStrokeFailure(string phase, ProcessingVariant variant, System.Exception ex)
    {
        _strokeFailures++;
        string variantName = variant.ToString();
        string exType = ExceptionTypeName.Of(ex);
        DeckleHudSource.Log.StrokeCreationAttemptFailed(phase, variantName, exType, ex.Message);

        if (_strokeIncidentOpen) return;
        _strokeIncidentOpen = true;
        DeckleHudSource.Log.StrokeCreationFailed(phase, variantName, exType, ex.Message);
    }

    private void NoteStrokeBuilt()
    {
        if (!_strokeIncidentOpen) return;
        _strokeIncidentOpen = false;
        DeckleHudSource.Log.StrokeCreationRecovered(_strokeFailures);
        _strokeFailures = 0;
    }
}
