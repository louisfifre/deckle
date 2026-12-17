using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Input;

namespace Deckle.Input;

// The buffered raw input read is incompatible with RIDEV_DEVNOTIFY, so read frames in the standard WndProc.
public sealed class RawInputHost : IDisposable
{
    private const string ClassName = "DeckleInputHost";
    private const int StopTimeoutMs = 3000;

    private static readonly Stopwatch s_clock = Stopwatch.StartNew();

    private readonly object _stateLock = new();
    private readonly Dictionary<IntPtr, (TouchpadParser Parser, ContactFrameAssembler Assembler)> _devices = new();
    private readonly HashSet<IntPtr> _failedDevices = new();

    private Thread? _thread;
    private uint _threadId;
    private IntPtr _hwnd;
    private ushort _classAtom;
    private IntPtr _hInstance;
    private NativeMethods.WndProc? _wndProcDelegate;

    private IntPtr _rawBuffer;
    private int _rawBufferSize;
    private byte[] _hidPayload = new byte[256];

    private volatile bool _running;

    private string _pumpFailure = "";

    private volatile TouchpadCapabilities? _touchpad;

    public event Action<ContactFrame>? FrameAssembled;

    public event Action<TouchpadCapabilities>? TouchpadConnected;

    public event Action? TouchpadDisconnected;

    public TouchpadCapabilities? Touchpad => _touchpad;

    public bool IsRunning => _running;

    public static double NowMs => s_clock.ElapsedTicks * 1000.0 / Stopwatch.Frequency;

    public bool Start()
    {
        lock (_stateLock)
        {
            if (_running) return true;

            using var ready = new ManualResetEventSlim(false);
            Exception? startError = null;
            bool started = false;
            _pumpFailure = "";

            _thread = new Thread(() =>
            {
                try
                {
                    SetupWindow();
                    started = true;
                }
                catch (Exception ex)
                {
                    startError = ex;
                }
                finally
                {
                    ready.Set();
                }

                if (started) RunPump();
            })
            {
                Name = "Deckle Input",
                IsBackground = true,
            };
            _thread.Start();
            ready.Wait();

            if (!started)
            {
                DeckleInputSource.Log.HostStartFailed(
                    ExceptionTypeName.Of(startError, "(unknown)"),
                    startError?.Message ?? "(no message)",
                    startError is Win32Exception win32 ? win32.NativeErrorCode : 0);
                _thread = null;
                return false;
            }

            _running = true;
            return true;
        }
    }

    public void Stop()
    {
        Thread? thread;
        lock (_stateLock)
        {
            if (!_running || _thread is null) return;
            _running = false;
            thread = _thread;
            _thread = null;
        }

        RawInputInterop.PostThreadMessage(_threadId, RawInputInterop.WM_QUIT, IntPtr.Zero, IntPtr.Zero);
        if (!thread.Join(StopTimeoutMs))
        {
            DeckleInputSource.Log.HostStopTimedOut(DeckleInputSource.TouchpadHost, StopTimeoutMs);
            DeckleInputSource.Log.HostStopped("failed", "stop_timed_out");
            return;
        }

        string failure = _pumpFailure;
        _pumpFailure = "";
        DeckleInputSource.Log.HostStopped(failure.Length == 0 ? "completed" : "failed", failure);
    }

    public void Dispose() => Stop();

    private void SetupWindow()
    {
        _threadId = RawInputInterop.GetCurrentThreadId();

        _hInstance = NativeMethods.GetModuleHandle(null);
        if (_hInstance == IntPtr.Zero)
            throw new Win32Exception(Marshal.GetLastWin32Error(), "GetModuleHandle failed");

        _wndProcDelegate = WndProc;

        var wc = new WNDCLASSEX
        {
            cbSize        = (uint)Marshal.SizeOf<WNDCLASSEX>(),
            lpfnWndProc   = Marshal.GetFunctionPointerForDelegate(_wndProcDelegate),
            hInstance     = _hInstance,
            lpszClassName = ClassName,
        };

        _classAtom = NativeMethods.RegisterClassEx(ref wc);
        if (_classAtom == 0)
            throw new Win32Exception(Marshal.GetLastWin32Error(), $"RegisterClassEx('{ClassName}') failed");

        _hwnd = NativeMethods.CreateWindowEx(
            dwExStyle:    0,
            lpClassName:  ClassName,
            lpWindowName: null,
            dwStyle:      0,
            x: 0, y: 0, nWidth: 0, nHeight: 0,
            hWndParent:   NativeMethods.HWND_MESSAGE,
            hMenu:        IntPtr.Zero,
            hInstance:    _hInstance,
            lpParam:      IntPtr.Zero);

        if (_hwnd == IntPtr.Zero)
        {
            int err = Marshal.GetLastWin32Error();
            NativeMethods.UnregisterClass(ClassName, _hInstance);
            throw new Win32Exception(err, "CreateWindowEx(HWND_MESSAGE) failed");
        }

        var registration = new[]
        {
            new RAWINPUTDEVICE
            {
                usUsagePage = RawInputInterop.UsagePageDigitizer,
                usUsage     = RawInputInterop.UsageTouchpad,
                dwFlags     = NativeMethods.RIDEV_INPUTSINK | RawInputInterop.RIDEV_DEVNOTIFY,
                hwndTarget  = _hwnd,
            },
        };
        if (!NativeMethods.RegisterRawInputDevices(
                registration, 1, (uint)Marshal.SizeOf<RAWINPUTDEVICE>()))
        {
            int err = Marshal.GetLastWin32Error();
            TearDownWindow();
            throw new Win32Exception(err, "RegisterRawInputDevices failed");
        }

        ProbeExistingTouchpads();
        DeckleInputSource.Log.HostStarted(_devices.Count);
        DeckleInputSource.Log.HostStartedDetail(_hwnd.ToInt64(), (int)_threadId);
    }

    private void RunPump()
    {
        try
        {
            int result;
            while ((result = RawInputInterop.GetMessage(out var msg, IntPtr.Zero, 0, 0)) > 0)
            {
                RawInputInterop.TranslateMessage(ref msg);
                RawInputInterop.DispatchMessage(ref msg);
            }

            if (result < 0)
            {
                int err = Marshal.GetLastWin32Error();
                _pumpFailure = "get_message_failed";
                DeckleInputSource.Log.InputPumpFailed(
                    DeckleInputSource.TouchpadHost, _pumpFailure, err, "", "");
            }
        }
        catch (Exception ex)
        {
            LogPumpException(ex);
            throw;
        }

        TearDownPump();
    }

    private void LogPumpException(Exception ex)
    {
        if (_pumpFailure.Length != 0) return;
        _pumpFailure = "exception";
        DeckleInputSource.Log.InputPumpFailed(
            DeckleInputSource.TouchpadHost, _pumpFailure, 0, ExceptionTypeName.Of(ex), ex.Message);
    }

    private void TearDownPump()
    {
        var unregister = new[]
        {
            new RAWINPUTDEVICE
            {
                usUsagePage = RawInputInterop.UsagePageDigitizer,
                usUsage     = RawInputInterop.UsageTouchpad,
                dwFlags     = RawInputInterop.RIDEV_REMOVE,
                hwndTarget  = IntPtr.Zero,
            },
        };
        NativeMethods.RegisterRawInputDevices(unregister, 1, (uint)Marshal.SizeOf<RAWINPUTDEVICE>());

        foreach (var (parser, _) in _devices.Values) parser.Dispose();
        _devices.Clear();
        _failedDevices.Clear();
        _touchpad = null;

        TearDownWindow();

        if (_rawBuffer != IntPtr.Zero)
        {
            Marshal.FreeHGlobal(_rawBuffer);
            _rawBuffer = IntPtr.Zero;
            _rawBufferSize = 0;
        }
    }

    private void TearDownWindow()
    {
        if (_hwnd != IntPtr.Zero)
        {
            NativeMethods.DestroyWindow(_hwnd);
            _hwnd = IntPtr.Zero;
        }
        if (_classAtom != 0)
        {
            NativeMethods.UnregisterClass(ClassName, _hInstance);
            _classAtom = 0;
        }
    }

    private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        try
        {
            switch (msg)
            {
                case NativeMethods.WM_INPUT:
                    HandleInput(lParam);
                    break;

                case RawInputInterop.WM_INPUT_DEVICE_CHANGE:
                    HandleDeviceChange((int)wParam, lParam);
                    break;
            }
        }
        catch (Exception ex)
        {
            LogPumpException(ex);
            throw;
        }
        return NativeMethods.DefWindowProc(hWnd, msg, wParam, lParam);
    }

    private void ProbeExistingTouchpads()
    {
        uint count = 0;
        uint listEntrySize = (uint)Marshal.SizeOf<RawInputInterop.RAWINPUTDEVICELIST>();
        if (RawInputInterop.GetRawInputDeviceList(null, ref count, listEntrySize) != 0)
        {
            DeckleInputSource.Log.TouchpadEnumerationFailed("count", Marshal.GetLastWin32Error());
            return;
        }
        if (count == 0)
        {
            DeckleInputSource.Log.TouchpadAbsent();
            return;
        }

        var list = new RawInputInterop.RAWINPUTDEVICELIST[count];
        if (RawInputInterop.GetRawInputDeviceList(list, ref count, listEntrySize) == unchecked((uint)-1))
        {
            DeckleInputSource.Log.TouchpadEnumerationFailed("list", Marshal.GetLastWin32Error());
            return;
        }

        bool found = false;
        for (int i = 0; i < count; i++)
        {
            if (list[i].dwType != RawInputInterop.RIM_TYPEHID) continue;
            if (TryAttachDevice(list[i].hDevice)) found = true;
        }

        if (!found) DeckleInputSource.Log.TouchpadAbsent();
    }

    private bool TryAttachDevice(IntPtr hDevice)
    {
        if (_devices.ContainsKey(hDevice) || _failedDevices.Contains(hDevice)) return false;

        var parser = TouchpadParser.TryCreate(hDevice, out string? failure);
        if (parser is null)
        {
            if (failure is not null && failure != TouchpadParser.NotTouchpadCollection)
                DeckleInputSource.Log.ParserCreateFailed(failure);
            _failedDevices.Add(hDevice);
            return false;
        }

        _devices[hDevice] = (parser, new ContactFrameAssembler());
        _touchpad = parser.Capabilities;

        var c = parser.Capabilities;
        DeckleInputSource.Log.TouchpadDetected();
        DeckleInputSource.Log.TouchpadDetectedDetail(
            c.DeviceName, c.VendorId, c.ProductId,
            c.XMin, c.XMax, c.YMin, c.YMax, c.ContactSlots, c.ReportByteLength);

        TouchpadConnected?.Invoke(c);
        return true;
    }

    private void HandleDeviceChange(int change, IntPtr hDevice)
    {
        switch (change)
        {
            case RawInputInterop.GIDC_ARRIVAL:
                if (TryAttachDevice(hDevice))
                    DeckleInputSource.Log.TouchpadArrived();
                break;

            case RawInputInterop.GIDC_REMOVAL:
                _failedDevices.Remove(hDevice);
                if (_devices.Remove(hDevice, out var entry))
                {
                    entry.Parser.Dispose();
                    if (_devices.Count == 0)
                    {
                        _touchpad = null;
                        DeckleInputSource.Log.TouchpadRemoved();
                        TouchpadDisconnected?.Invoke();
                    }
                }
                break;
        }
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
            _rawBufferSize = (int)Math.Max(size, 1024);
            _rawBuffer = Marshal.AllocHGlobal(_rawBufferSize);
        }

        if (RawInputInterop.GetRawInputData(
                lParam, RawInputInterop.RID_INPUT, _rawBuffer, ref size, headerSize) != size)
            return;

        var header = Marshal.PtrToStructure<RawInputInterop.RAWINPUTHEADER>(_rawBuffer);
        if (header.dwType != RawInputInterop.RIM_TYPEHID) return;

        if (!_devices.TryGetValue(header.hDevice, out var device))
        {
            if (!TryAttachDevice(header.hDevice)) return;
            device = _devices[header.hDevice];
        }

        int hidOffset = (int)headerSize;
        int sizeHid = Marshal.ReadInt32(_rawBuffer, hidOffset);
        int reportCount = Marshal.ReadInt32(_rawBuffer, hidOffset + 4);
        int payloadBytes = sizeHid * reportCount;
        int payloadOffset = hidOffset + 8;
        if (sizeHid <= 0 || reportCount <= 0 || payloadOffset + payloadBytes > size) return;

        if (_hidPayload.Length < payloadBytes)
            _hidPayload = new byte[Math.Max(payloadBytes, _hidPayload.Length * 2)];
        Marshal.Copy(_rawBuffer + payloadOffset, _hidPayload, 0, payloadBytes);

        double now = NowMs;
        ReadOnlySpan<TouchpadReport> reports = device.Parser.Parse(_hidPayload, 0, sizeHid, reportCount);
        foreach (TouchpadReport report in reports)
        {
            var frame = device.Assembler.Add(report, now);
            if (frame is null) continue;

            FrameAssembled?.Invoke(frame);
        }
    }
}
