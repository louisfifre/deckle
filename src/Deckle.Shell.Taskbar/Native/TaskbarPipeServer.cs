using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using Deckle.Diagnostics;

namespace Deckle.Shell.Taskbar;

internal sealed class TaskbarPipeServer : IAsyncDisposable
{
    private readonly string _pipeName;
    private readonly bool _allowPackagedClients;
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private volatile Stream? _client;
    private int _connections;
    private readonly Func<NamedPipeServerStream> _createPipe;
    private readonly TimeSpan _firstRetry;
    private readonly TimeSpan _retryCeiling;

    public TaskbarPipeServer(string pipeName, bool allowPackagedClients = false)
        : this(pipeName, allowPackagedClients, createPipe: null, firstRetry: null) { }

    internal TaskbarPipeServer(string pipeName, bool allowPackagedClients,
        Func<NamedPipeServerStream>? createPipe, TimeSpan? firstRetry)
    {
        _pipeName = pipeName;
        _allowPackagedClients = allowPackagedClients;
        _createPipe = createPipe ?? CreatePipe;
        _firstRetry = firstRetry ?? TimeSpan.FromSeconds(1);
        _retryCeiling = TimeSpan.FromSeconds(30) > _firstRetry ? TimeSpan.FromSeconds(30) : _firstRetry;
    }

    public static string NameFor(TaskbarTarget target, string? instance = null)
    {
        using var current = System.Diagnostics.Process.GetCurrentProcess();
        return target.PipeName(current.SessionId, instance);
    }

    public static string DefaultName() => NameFor(TaskbarTarget.Explorer);

    public bool IsConnected => _client is not null;

    public int Connections => Volatile.Read(ref _connections);

    public event Action<NativeMessage>? MessageReceived;

    public event Action? ClientConnected;
    public event Action? ClientDisconnected;

    public async Task RunAsync(CancellationToken cancellation)
    {
        TimeSpan retry = _firstRetry;
        bool failing = false;
        while (!cancellation.IsCancellationRequested)
        {
            try
            {
                await ServeOneClientAsync(cancellation, onPipeReady: () =>
                {
                    if (!failing) return;
                    failing = false;
                    retry = _firstRetry;
                    DeckleShellTaskbarSource.Log.TaskbarPipeServerRecovered();
                }).ConfigureAwait(false);
                retry = _firstRetry;
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception exception)
            {
                if (!failing)
                {
                    failing = true;
                    DeckleShellTaskbarSource.Log.TaskbarPipeServerFailed(ExceptionTypeName.Of(exception), (int)retry.TotalSeconds);
                }
                try { await Task.Delay(retry, cancellation).ConfigureAwait(false); }
                catch (OperationCanceledException) { return; }
                retry = TimeSpan.FromTicks(Math.Min(retry.Ticks * 2, _retryCeiling.Ticks));
            }
        }
    }

    private async Task ServeOneClientAsync(CancellationToken cancellation, Action onPipeReady)
    {
        NamedPipeServerStream pipe = _createPipe();
        try
        {
            onPipeReady();
            await pipe.WaitForConnectionAsync(cancellation).ConfigureAwait(false);

            Interlocked.Increment(ref _connections);
            _client = pipe;
            ClientConnected?.Invoke();
            try
            {
                using var reader = new StreamReader(pipe, JsonLineFraming.Utf8, false, 4096, leaveOpen: true);
                bool handlerFailing = false;
                while (await reader.ReadLineAsync(cancellation).ConfigureAwait(false) is { } line)
                {
                    if (line.Length == 0) continue;
                    try
                    {
                        MessageReceived?.Invoke(NativeMessage.Parse(line));
                        handlerFailing = false;
                    }
                    catch (Exception exception) when (exception is not OperationCanceledException)
                    {
                        if (handlerFailing) continue;
                        handlerFailing = true;
                        DeckleShellTaskbarSource.Log.TaskbarPipeLineFailed(ExceptionTypeName.Of(exception));
                    }
                }
            }
            catch (IOException) { }
            finally
            {
                _client = null;
                ClientDisconnected?.Invoke();
            }
        }
        finally
        {
            await pipe.DisposeAsync().ConfigureAwait(false);
        }
    }

    public async Task<bool> SendAsync(string json, CancellationToken cancellation = default)
    {
        byte[] bytes = JsonLineFraming.Frame(json);
        await _writeLock.WaitAsync(cancellation).ConfigureAwait(false);
        try
        {
            Stream? client = _client;
            if (client is null) return false;
            await client.WriteAsync(bytes, cancellation).ConfigureAwait(false);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
        finally
        {
            _writeLock.Release();
        }
    }

    private NamedPipeServerStream CreatePipe()
    {
        var security = new PipeSecurity();
        SecurityIdentifier user = WindowsIdentity.GetCurrent().User!;
        security.AddAccessRule(new PipeAccessRule(user, PipeAccessRights.FullControl, AccessControlType.Allow));
        if (_allowPackagedClients)
        {
            var allPackages = new SecurityIdentifier("S-1-15-2-1");
            security.AddAccessRule(new PipeAccessRule(allPackages, PipeAccessRights.ReadWrite, AccessControlType.Allow));
        }

        return NamedPipeServerStreamAcl.Create(
            _pipeName, PipeDirection.InOut, maxNumberOfServerInstances: 1,
            PipeTransmissionMode.Byte, PipeOptions.Asynchronous,
            inBufferSize: 64 * 1024, outBufferSize: 64 * 1024, security);
    }

    public ValueTask DisposeAsync()
    {
        _writeLock.Dispose();
        return ValueTask.CompletedTask;
    }
}



