using Deckle.Input;

namespace Deckle.Shell.Taskbar;

public sealed class WindowsKeyTapDetector
{
    private const ushort VkLeftWindows = 0x5B;
    private const ushort VkRightWindows = 0x5C;

    private const int Left = 1;
    private const int Right = 2;

    private bool _enabled;

    private int _held;

    private bool _shortcut;

    public bool Enabled
    {
        get => _enabled;
        set
        {
            if (_enabled == value) return;
            _enabled = value;
            _held = 0;
            _shortcut = false;
        }
    }

    public WindowsKeyAction OnKey(in KeyboardKeyEvent key)
    {
        if (!_enabled || key.IsInjected) return WindowsKeyAction.None;

        int bit = BitOf(key.VirtualKey);
        return bit == 0
            ? OnOtherKey(key.IsKeyDown)
            : key.IsKeyDown ? OnWindowsDown(bit) : OnWindowsUp(bit);
    }

    private static int BitOf(ushort virtualKey) => virtualKey switch
    {
        VkLeftWindows => Left,
        VkRightWindows => Right,
        _ => 0,
    };

    private WindowsKeyAction OnWindowsDown(int bit)
    {
        if ((_held & bit) != 0 && !_shortcut) return WindowsKeyAction.None;

        if (_held != 0 && !_shortcut)
        {
            _held |= bit;
            return WindowsKeyAction.None;
        }

        // After another key goes down the keyboard repeats it, not the Windows key; Win+L swallows the Windows key release.
        _held = bit;
        _shortcut = false;
        return WindowsKeyAction.SuppressStart;
    }

    private WindowsKeyAction OnWindowsUp(int bit)
    {
        if ((_held & bit) == 0) return WindowsKeyAction.None;

        _held &= ~bit;
        if (_held != 0) return WindowsKeyAction.None;

        bool lone = !_shortcut;
        _shortcut = false;
        return lone ? WindowsKeyAction.FocusTaskbar : WindowsKeyAction.None;
    }

    private WindowsKeyAction OnOtherKey(bool isKeyDown)
    {
        if (isKeyDown && _held != 0) _shortcut = true;
        return WindowsKeyAction.None;
    }

    public void OnPointer()
    {
        if (_enabled && _held != 0) _shortcut = true;
    }
}
