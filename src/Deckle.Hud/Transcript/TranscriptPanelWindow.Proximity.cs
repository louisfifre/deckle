using Microsoft.UI.Xaml;
using Deckle.Core;

namespace Deckle.Hud;

public sealed partial class TranscriptPanelWindow : Window
{
    private const double NEAR_RADIUS_DIP = 10;
    private const double FAR_RADIUS_DIP  = 128;
    private const byte   NEAR_ALPHA      = 20;
    private const byte   FAR_ALPHA       = 255;

    private readonly Action _onCursorMoved;
    private bool _proximityActive;
    private byte _proximityAlpha = FAR_ALPHA;

    private void BeginProximity()
    {
        if (_proximityActive || !_shown) return;
        _proximityActive = true;
        _cursorSignal.Moved += _onCursorMoved;
        UpdateProximity();
    }

    private void EndProximity()
    {
        if (!_proximityActive) return;
        _proximityActive = false;
        _cursorSignal.Moved -= _onCursorMoved;
    }

    private void UpdateProximity()
    {
        byte alpha = ComputeProximityAlpha();
        if (alpha == _proximityAlpha) return;
        _proximityAlpha = alpha;
        _fade.FadeTo(alpha, instant: true);
    }

    private byte ComputeProximityAlpha()
    {
        if (!NativeMethods.GetCursorPos(out var cursor)) return _proximityAlpha;

        var pos  = AppWindow.Position;
        var size = AppWindow.Size;
        double distancePx = ProximityFade.DistanceToRectPx(
            cursor.X, cursor.Y,
            pos.X, pos.Y, pos.X + size.Width, pos.Y + size.Height);

        return ProximityFade.Alpha(
            distancePx, _dpiScale, NEAR_RADIUS_DIP, FAR_RADIUS_DIP, NEAR_ALPHA, FAR_ALPHA);
    }
}
