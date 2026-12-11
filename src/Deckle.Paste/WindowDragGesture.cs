namespace Deckle.Paste;

public sealed class WindowDragGesture
{
    private bool _pressed;
    private int _pressX;
    private int _pressY;
    private int _windowX;
    private int _windowY;

    public bool IsMoving { get; private set; }

    public void Press(int cursorX, int cursorY, int windowX, int windowY)
    {
        _pressed = true;
        IsMoving = false;
        _pressX = cursorX;
        _pressY = cursorY;
        _windowX = windowX;
        _windowY = windowY;
    }

    public bool TryMove(int cursorX, int cursorY, int thresholdX, int thresholdY, out int windowX, out int windowY)
    {
        windowX = _windowX;
        windowY = _windowY;
        if (!_pressed) return false;

        int travelX = cursorX - _pressX;
        int travelY = cursorY - _pressY;
        if (!IsMoving && Math.Abs(travelX) < thresholdX && Math.Abs(travelY) < thresholdY) return false;

        IsMoving = true;
        windowX = _windowX + travelX;
        windowY = _windowY + travelY;
        return true;
    }

    public void End()
    {
        _pressed = false;
        IsMoving = false;
    }
}
