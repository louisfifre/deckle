using Deckle.Input;

namespace Deckle.Shell.Taskbar;

public sealed class WindowsKeyTaskbarFocus : IDisposable
{
    private readonly IKeyboardInputHost _host;
    private readonly IWindowsKeyInjector _injector;
    private readonly WindowsKeyTapDetector _detector = new();

    private readonly object _stateGate = new();

    private readonly object _detectorGate = new();

    private bool _armed;

    private bool _sendFailing;

    public WindowsKeyTaskbarFocus(IKeyboardInputHost host, IWindowsKeyInjector injector)
    {
        _host = host;
        _injector = injector;
    }

    public bool IsArmed
    {
        get { lock (_stateGate) return _armed; }
    }

    public void Reconcile(bool wanted)
    {
        lock (_stateGate)
        {
            if (wanted == _armed) return;
            if (wanted) Arm();
            else Disarm();
        }
    }

    public void Dispose()
    {
        lock (_stateGate)
        {
            if (_armed) Disarm();
        }
    }

    private void Arm()
    {
        _host.KeyReceived += OnKey;
        _host.PointerInteraction += OnPointer;
        _host.WheelObserved += OnWheel;
        if (!_host.Start())
        {
            _host.KeyReceived -= OnKey;
            _host.PointerInteraction -= OnPointer;
            _host.WheelObserved -= OnWheel;
            DeckleShellTaskbarSource.Log.WindowsKeyFocusUnavailable("host_start_failed");
            return;
        }

        lock (_detectorGate) _detector.Enabled = true;
        _armed = true;
        DeckleShellTaskbarSource.Log.WindowsKeyFocusArmed();
    }

    private void Disarm()
    {
        lock (_detectorGate) _detector.Enabled = false;
        _host.KeyReceived -= OnKey;
        _host.PointerInteraction -= OnPointer;
        _host.WheelObserved -= OnWheel;
        _host.Stop();
        _armed = false;
        DeckleShellTaskbarSource.Log.WindowsKeyFocusDisarmed();
    }

    private void OnKey(KeyboardKeyEvent key)
    {
        WindowsKeyAction action;
        lock (_detectorGate) action = _detector.OnKey(key);

        switch (action)
        {
            case WindowsKeyAction.SuppressStart:
                NoteSend("suppress_start", _injector.SuppressStart());
                break;

            case WindowsKeyAction.FocusTaskbar:
                bool sent = _injector.FocusTaskbar();
                NoteSend("focus_taskbar", sent);
                DeckleShellTaskbarSource.Log.WindowsKeyTapHandledDetail(sent);
                break;
        }
    }

    private void OnPointer()
    {
        lock (_detectorGate) _detector.OnPointer();
    }

    private void OnWheel(MouseWheelEvent wheel) => OnPointer();

    private void NoteSend(string step, bool sent)
    {
        if (!sent)
        {
            if (_sendFailing) return;
            _sendFailing = true;
            DeckleShellTaskbarSource.Log.WindowsKeyInjectionFailed(step, _injector.LastWin32Error);
        }
        else if (_sendFailing)
        {
            _sendFailing = false;
            DeckleShellTaskbarSource.Log.WindowsKeyInjectionRecovered();
        }
    }
}
