namespace Deckle.Shell.Taskbar;

internal interface ITaskbarEngine : IAsyncDisposable
{
    bool IsConnected { get; }

    bool HeldOff { get; }

    event Action<NativeMessage>? MessageReceived;

    event Action? Disconnected;

    InjectionResult Start();

    InjectionResult Inject(string trigger);

    Task<bool> SendAsync(string json, CancellationToken cancellation = default);

    Task<bool> StopEngineAsync();
}
