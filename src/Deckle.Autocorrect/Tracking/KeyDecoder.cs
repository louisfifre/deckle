using System.Text;
using Deckle.Core;
using Deckle.Autocorrect;
using Deckle.Input;

namespace Deckle.Autocorrect;

public sealed class KeyDecoder
{
    internal delegate int ToUnicodeFn(ushort vk, ushort scanCode, byte[] keyState, StringBuilder buffer);

    private const ushort VK_BACK = 0x08, VK_TAB = 0x09, VK_RETURN = 0x0D;
    private const ushort VK_SHIFT = 0x10, VK_CONTROL = 0x11, VK_MENU = 0x12;
    private const ushort VK_CAPITAL = 0x14, VK_ESCAPE = 0x1B;
    private const ushort VK_PRIOR = 0x21, VK_NEXT = 0x22, VK_END = 0x23, VK_HOME = 0x24;
    private const ushort VK_LEFT = 0x25, VK_UP = 0x26, VK_RIGHT = 0x27, VK_DOWN = 0x28;
    private const ushort VK_DELETE = 0x2E;
    private const ushort VK_LWIN = 0x5B, VK_RWIN = 0x5C;
    private const ushort VK_LSHIFT = 0xA0, VK_RSHIFT = 0xA1;
    private const ushort VK_LCONTROL = 0xA2, VK_RCONTROL = 0xA3;
    private const ushort VK_LMENU = 0xA4, VK_RMENU = 0xA5;

    private const uint TOUNICODE_NOSTATECHANGE = 0x4;

    private readonly ToUnicodeFn _toUnicode;
    private readonly byte[] _keyState = new byte[256];
    private readonly StringBuilder _translationBuffer = new(8);

    private bool _lShift, _rShift, _genShift;
    private bool _lCtrl, _rCtrl, _genCtrl;
    private bool _lAlt, _rAlt, _genAlt;
    private bool _lWin, _rWin;
    private bool _capsToggled;

    public bool ShiftDown => _lShift || _rShift || _genShift;
    private bool CtrlDown => _lCtrl || _rCtrl || _genCtrl;
    private bool AltDown => _lAlt || _rAlt || _genAlt;
    private bool WinDown => _lWin || _rWin;

    public KeyDecoder()
    {
        _toUnicode = RealToUnicode;
        _capsToggled = (KeyboardStateInterop.GetKeyState(VK_CAPITAL) & 1) != 0;
    }

    internal KeyDecoder(ToUnicodeFn toUnicode, bool capsToggled = false)
    {
        _toUnicode = toUnicode;
        _capsToggled = capsToggled;
    }

    internal bool CapsToggled => _capsToggled;

    public Keystroke? Decode(KeyboardKeyEvent e)
    {
        if (TryUpdateModifier(e))
            return null;

        if (!e.IsKeyDown)
            return null;

        ushort vk = e.VirtualKey;
        double t = e.TimestampMs;

        bool altGr = CtrlDown && AltDown;
        if (WinDown)
            return Keystroke.Of(KeystrokeKind.Shortcut, t);
        if (CtrlDown && !altGr)
            return Keystroke.Of(KeystrokeKind.Shortcut, t);
        if (AltDown && !CtrlDown)
            return Keystroke.Of(KeystrokeKind.Shortcut, t);

        switch (vk)
        {
            case VK_BACK: return Keystroke.Of(KeystrokeKind.Backspace, t);
            case VK_RETURN: return Keystroke.Of(KeystrokeKind.Enter, t);
            case VK_TAB: return Keystroke.Of(KeystrokeKind.Tab, t);
            case VK_ESCAPE: return Keystroke.Of(KeystrokeKind.Escape, t);
            case VK_DELETE: return Keystroke.Of(KeystrokeKind.Delete, t);
            case VK_PRIOR or VK_NEXT or VK_END or VK_HOME
              or VK_LEFT or VK_UP or VK_RIGHT or VK_DOWN:
                return Keystroke.Of(KeystrokeKind.Navigation, t);
        }

        return Translate(vk, e.ScanCode, altGr, t);
    }

    private Keystroke Translate(ushort vk, ushort scanCode, bool altGr, double t)
    {
        BuildKeyState(altGr);
        _translationBuffer.Clear();
        int code = _toUnicode(vk, scanCode, _keyState, _translationBuffer);

        if (code > 0)
            return new Keystroke(
                KeystrokeKind.Text,
                _translationBuffer.ToString(0, Math.Min(code, _translationBuffer.Length)),
                t);
        if (code < 0)
            return Keystroke.Of(KeystrokeKind.DeadKey, t);
        return Keystroke.Of(KeystrokeKind.Other, t);
    }

    private void BuildKeyState(bool altGr)
    {
        Array.Clear(_keyState);
        if (ShiftDown)
        {
            _keyState[VK_SHIFT] = 0x80;
            _keyState[VK_LSHIFT] = 0x80;
            _keyState[VK_RSHIFT] = 0x80;
        }
        if (altGr)
        {
            _keyState[VK_CONTROL] = 0x80;
            _keyState[VK_LCONTROL] = 0x80;
            _keyState[VK_MENU] = 0x80;
            _keyState[VK_RMENU] = 0x80;
        }
        if (_capsToggled)
            _keyState[VK_CAPITAL] = 0x01;
    }

    private bool TryUpdateModifier(KeyboardKeyEvent e)
    {
        bool down = e.IsKeyDown;
        switch (e.VirtualKey)
        {
            case VK_LSHIFT: _lShift = down; return true;
            case VK_RSHIFT: _rShift = down; return true;
            case VK_SHIFT: _genShift = down; return true;
            case VK_LCONTROL: _lCtrl = down; return true;
            case VK_RCONTROL: _rCtrl = down; return true;
            case VK_CONTROL: _genCtrl = down; return true;
            case VK_LMENU: _lAlt = down; return true;
            case VK_RMENU: _rAlt = down; return true;
            case VK_MENU: _genAlt = down; return true;
            case VK_LWIN: _lWin = down; return true;
            case VK_RWIN: _rWin = down; return true;
            case VK_CAPITAL:
                if (down) _capsToggled = !_capsToggled;
                return true;
            default:
                return false;
        }
    }

    private static int RealToUnicode(ushort vk, ushort scanCode, byte[] keyState, StringBuilder buffer)
    {
        uint threadId = NativeMethods.GetWindowThreadProcessId(NativeMethods.GetForegroundWindow(), out _);
        IntPtr hkl = KeyboardStateInterop.GetKeyboardLayout(threadId);
        buffer.EnsureCapacity(8);
        buffer.Length = 0;
        return KeyboardStateInterop.ToUnicodeEx(
            vk, scanCode, keyState, buffer, buffer.Capacity, TOUNICODE_NOSTATECHANGE, hkl);
    }
}
