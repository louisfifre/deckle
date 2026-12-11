using System.Runtime.InteropServices;
using System.Diagnostics.Tracing;
using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Input;

namespace Deckle.Input;

public sealed partial class KeyboardInputHost
{
    private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        try
        {
            if (msg == NativeMethods.WM_INPUT)
                HandleInput(lParam);
            else if (msg == RawInputInterop.WM_TIMER)
            {
                uint timerId = unchecked((uint)wParam.ToInt64());
                if (timerId == WheelObservationTimerId)
                    FlushExpiredWheelObservations();
                else if (timerId == HeartbeatTimerId)
                    OnHeartbeat();
            }
        }
        catch (Exception ex)
        {
            LogPumpException(ex);
            throw;
        }
        return NativeMethods.DefWindowProc(hWnd, msg, wParam, lParam);
    }

    private void HandleInput(IntPtr lParam)
    {
        uint size = 0;
        uint headerSize = (uint)Marshal.SizeOf<RawInputInterop.RAWINPUTHEADER>();
        if (RawInputInterop.GetRawInputData(
                lParam, RawInputInterop.RID_INPUT, IntPtr.Zero, ref size, headerSize) != 0 || size == 0)
            return;

        if (_rawBuffer == IntPtr.Zero || _rawBufferSize < size)
        {
            if (_rawBuffer != IntPtr.Zero) Marshal.FreeHGlobal(_rawBuffer);
            _rawBufferSize = (int)Math.Max(size, 256);
            _rawBuffer = Marshal.AllocHGlobal(_rawBufferSize);
        }

        if (RawInputInterop.GetRawInputData(
                lParam, RawInputInterop.RID_INPUT, _rawBuffer, ref size, headerSize) != size)
            return;

        var header = Marshal.PtrToStructure<RawInputInterop.RAWINPUTHEADER>(_rawBuffer);
        int dataOffset = (int)headerSize;

        switch (header.dwType)
        {
            case RawInputInterop.RIM_TYPEMOUSE:
                HandleMouse(dataOffset, header);
                break;

            case RawInputInterop.RIM_TYPEKEYBOARD:
                HandleKeyboard(dataOffset, header);
                break;
        }
    }

    private void HandleMouse(int dataOffset, RawInputInterop.RAWINPUTHEADER header)
    {
        ushort buttonFlags = (ushort)Marshal.ReadInt16(
            _rawBuffer, dataOffset + RawInputInterop.MouseButtonFlagsOffset);

        bool vertical   = (buttonFlags & RawInputInterop.RI_MOUSE_WHEEL)  != 0;
        bool horizontal = (buttonFlags & RawInputInterop.RI_MOUSE_HWHEEL) != 0;
        if (vertical || horizontal)
        {
            short delta = Marshal.ReadInt16(
                _rawBuffer, dataOffset + RawInputInterop.MouseButtonDataOffset);
            double timestampMs = MouseWheelTimestamp.ToSharedClock(
                unchecked((uint)RawInputInterop.GetMessageTime()),
                unchecked((uint)Environment.TickCount),
                RawInputHost.NowMs);
            bool rawWheelRollupEnabled = _mouseHook == IntPtr.Zero && IsKeyboardRollupEnabled();
            if (rawWheelRollupEnabled) _rollupWheel++;
            var wheelEvent = new MouseWheelEvent(
                Axis:        vertical ? WheelAxis.Vertical : WheelAxis.Horizontal,
                Delta:       delta,
                TimestampMs: timestampMs,
                Device:      header.hDevice,
                Source:      WheelEventSource.RawInput,
                IsInjected:  header.hDevice == IntPtr.Zero);
            if (_mouseHook == IntPtr.Zero)
                WheelObserved?.Invoke(wheelEvent);
            else
                ObserveWheel(in wheelEvent);
            if (rawWheelRollupEnabled) TrackRollup(RawInputHost.NowMs);
            return;
        }

        if ((buttonFlags & RawInputInterop.RI_MOUSE_ANY_BUTTON_DOWN) == 0) return;

        _mouseInteractions.ObserveRawButtonDown(_mouseHook != IntPtr.Zero);
    }

    private void HandleKeyboard(int dataOffset, RawInputInterop.RAWINPUTHEADER header)
    {
        ushort vkey = (ushort)Marshal.ReadInt16(
            _rawBuffer, dataOffset + RawInputInterop.KeyboardVKeyOffset);
        if (vkey == RawInputInterop.VKEY_OVERRUN) return;

        ushort makeCode = (ushort)Marshal.ReadInt16(
            _rawBuffer, dataOffset + RawInputInterop.KeyboardMakeCodeOffset);
        ushort flags = (ushort)Marshal.ReadInt16(
            _rawBuffer, dataOffset + RawInputInterop.KeyboardFlagsOffset);

        uint extraInfo = (uint)Marshal.ReadInt32(
            _rawBuffer, dataOffset + RawInputInterop.KeyboardExtraInfoOffset);

        var evt = new KeyboardKeyEvent(
            VirtualKey:  vkey,
            ScanCode:    makeCode,
            IsKeyDown:   (flags & RawInputInterop.RI_KEY_BREAK) == 0,
            IsExtended:  (flags & RawInputInterop.RI_KEY_E0) != 0,
            IsInjected:  header.hDevice == IntPtr.Zero,
            TimestampMs: RawInputHost.NowMs,
            ExtraInfo:   extraInfo);

        bool rollupEnabled = IsKeyboardRollupEnabled();
        if (rollupEnabled)
        {
            _rollupKeys++;
            if (evt.IsInjected) _rollupInjectedFiltered++;
        }
        KeyReceived?.Invoke(evt);
        if (rollupEnabled) TrackRollup(evt.TimestampMs);
    }

}
