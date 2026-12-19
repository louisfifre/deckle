using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;
using Deckle.Diagnostics;

namespace Deckle.Anytype;

internal interface IGatewayProcess : IDisposable
{
    int Id { get; }
    DateTimeOffset? StartedAt { get; }
    bool HasExited { get; }
    int? ExitCode { get; }
    Task WaitForExitAsync(CancellationToken ct);
    bool TryKill(out string exType, out string exMessage);
}

internal interface IGatewayProcesses
{
    BackendListenerSnapshot InspectListener();
    string? ExecutablePathOf(int processId);
    IReadOnlyList<int> FindGatewayProcessIds();
    IGatewayProcess? Open(int processId);
    IGatewayProcess Spawn(string executablePath);
    bool RequestStop(int processId);
    string? CurrentKeyFingerprint();
    Task<string?> ReadHeldKeyFingerprintAsync(CancellationToken ct);
}

internal sealed class GatewayProcesses : IGatewayProcesses
{
    private static readonly HttpClient Health = new() { Timeout = TimeSpan.FromSeconds(3) };

    private readonly BackendListenerOwner _listener = new(GatewayContract.Port);

    public string? CurrentKeyFingerprint()
    {
        try
        {
            return GatewayKeyFingerprint.Of(AnytypeCredentials.Load());
        }
        catch (Exception ex) when (ex is InvalidOperationException or Deckle.Security.SecretVaultException)
        {
            return null;
        }
    }

    public async Task<string?> ReadHeldKeyFingerprintAsync(CancellationToken ct)
    {
        try
        {
            using HttpResponseMessage response = await Health
                .GetAsync($"http://127.0.0.1:{GatewayContract.Port}{GatewayContract.HealthPath}", ct)
                .ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) return null;
            using JsonDocument body = await JsonDocument.ParseAsync(
                await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false), cancellationToken: ct)
                .ConfigureAwait(false);
            return body.RootElement.TryGetProperty(GatewayContract.KeyFingerprintProperty, out JsonElement value)
                && value.ValueKind == JsonValueKind.String
                ? value.GetString()
                : null;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException
            && !ct.IsCancellationRequested)
        {
            return null;
        }
    }

    public BackendListenerSnapshot InspectListener() => _listener.Inspect();

    public string? ExecutablePathOf(int processId)
    {
        try
        {
            using Process process = Process.GetProcessById(processId);
            string? path = process.MainModule?.FileName;
            return path is null ? null : Path.GetFullPath(path);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }

    public IReadOnlyList<int> FindGatewayProcessIds()
    {
        var ids = new List<int>();
        foreach (Process process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(GatewayContract.ExecutableName)))
        {
            ids.Add(process.Id);
            process.Dispose();
        }
        return ids;
    }

    public IGatewayProcess? Open(int processId)
    {
        try
        {
            return new GatewayProcess(Process.GetProcessById(processId));
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return null;
        }
    }

    public IGatewayProcess Spawn(string executablePath)
    {
        Process process = Process.Start(new ProcessStartInfo
        {
            FileName         = executablePath,
            UseShellExecute  = false,
            CreateNoWindow   = true,
            WorkingDirectory = Path.GetDirectoryName(executablePath) ?? string.Empty,
        }) ?? throw new InvalidOperationException("Process.Start returned no process.");
        return new GatewayProcess(process);
    }

    public bool RequestStop(int processId)
    {
        if (!EventWaitHandle.TryOpenExisting(GatewayContract.StopEventName(processId), out EventWaitHandle? stop))
            return false;
        using (stop)
            return stop.Set();
    }
}

internal sealed class GatewayProcess(Process process) : IGatewayProcess
{
    private readonly Process _process = process;

    public int Id { get; } = process.Id;

    public DateTimeOffset? StartedAt
    {
        get
        {
            try { return _process.StartTime; }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
            {
                return null;
            }
        }
    }

    public bool HasExited
    {
        get
        {
            try { return _process.HasExited; }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
            {
                return true;
            }
        }
    }

    public int? ExitCode
    {
        get
        {
            try { return _process.ExitCode; }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
            {
                return null;
            }
        }
    }

    public Task WaitForExitAsync(CancellationToken ct) => _process.WaitForExitAsync(ct);

    public bool TryKill(out string exType, out string exMessage)
    {
        exType = "";
        exMessage = "";
        try
        {
            _process.Kill();
            return true;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or NotSupportedException)
        {
            if (HasExited) return true;
            exType = ExceptionTypeName.Of(ex);
            exMessage = ex.Message;
            return false;
        }
    }

    public void Dispose() => _process.Dispose();
}
