using System.Diagnostics.Tracing;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using WinRT.Interop;
using Deckle.Core;
using Deckle.Catalog;
using Deckle.Diagnostics;
using Deckle.Shell;

namespace Deckle.Hud;

public sealed partial class HudWindow : Window
{
    private void EnableProximity()
    {
        if (!_proximityActive)
        {
            _proximityActive = true;
            _cursorSignal.Moved += UpdateProximity;
        }
        UpdateProximity();
    }

    private void DisableProximity()
    {
        if (!_proximityActive) return;
        _proximityActive = false;
        _cursorSignal.Moved -= UpdateProximity;
    }

    private void UpdateProximity()
    {
        if (!NativeMethods.GetCursorPos(out var cursor)) return;

        var pos  = AppWindow.Position;
        var size = AppWindow.Size;
        int left   = pos.X;
        int top    = pos.Y;
        int right  = pos.X + size.Width;
        int bottom = pos.Y + size.Height;

        double distancePx = ProximityFade.DistanceToRectPx(cursor.X, cursor.Y, left, top, right, bottom);
        double scale = _dpiScale;
        byte alpha = ProximityFade.Alpha(distancePx, scale, NEAR_RADIUS_DIP, FAR_RADIUS_DIP, MIN_ALPHA, MAX_ALPHA);
        if (alpha != _currentAlpha) SetAlphaImmediate(alpha);

        if (_proximityRollupEnabled)
        {
            int distDip = (int)Math.Round(distancePx / scale);
            _proximityRollup.Add(distDip, alpha);
        }
    }

    private void BeginProximitySession()
    {
        _proximityRollupEnabled = DeckleHudSource.Log.IsHudDetailEnabled(
            (EventKeywords)Keywords.Heartbeat);
        if (!_proximityRollupEnabled) return;

        _proximityRollup.Reset();
        _proximitySessionStopwatch = System.Diagnostics.Stopwatch.StartNew();
    }

    private void EndProximitySessionAndFlush()
    {
        if (!_proximityRollupEnabled) return;

        var sw = _proximitySessionStopwatch;
        _proximitySessionStopwatch = null;
        _proximityRollupEnabled = false;

        int samples = _proximityRollup.TotalSamples;
        if (samples == 0) return;

        byte minAlpha = _proximityRollup.MinAlpha;
        byte maxAlpha = _proximityRollup.MaxAlpha;

        if (minAlpha == maxAlpha) return;

        if (!DeckleHudSource.Log.IsHudDetailEnabled((EventKeywords)Keywords.Heartbeat)) return;

        int durationMs = sw is null ? 0 : (int)sw.ElapsedMilliseconds;
        var (p50, p95) = _proximityRollup.ComputePercentiles();

        DeckleHudSource.Log.ProximityRollup(
            durationMs, samples, minAlpha, maxAlpha, p50, p95);
    }
}
