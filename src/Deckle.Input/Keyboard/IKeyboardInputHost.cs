namespace Deckle.Input;

public interface IKeyboardInputHost
{
    event Action<KeyboardKeyEvent>? KeyReceived;

    event Action? PointerInteraction;

    event Action<MouseWheelEvent>? WheelObserved;

    event Action? FocusChanged;

    event Action? DrainRequested;

    void SetWheelInterceptor(IWheelInterceptor? interceptor);

    bool IsWheelInterceptionAvailable => true;

    void RequestDrain();

    bool Start();

    void Stop();
}
