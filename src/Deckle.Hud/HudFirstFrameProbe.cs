using System.Diagnostics;

namespace Deckle.Hud;

internal sealed class HudFirstFrameProbe
{
    private string? _state;
    private long _pressTimestamp;

    public bool IsArmed => _state is not null;

    public void Arm(string state, long pressTimestamp)
    {
        _state = state;
        _pressTimestamp = pressTimestamp;
    }

    public void Cancel() => _state = null;

    public void OnFrame(DeckleHudSource log, long nowTimestamp)
    {
        if (_state is null) return;
        string state = _state;
        _state = null;
        int ms = (int)Stopwatch.GetElapsedTime(_pressTimestamp, nowTimestamp).TotalMilliseconds;
        log.HudFirstFramePresented(state, ms);
    }
}
