using System.Diagnostics;
using System.Net.Http;
using System.Net.Sockets;
using Deckle.Diagnostics;

namespace Deckle.Anytype;

internal interface IBackendHealthProbe : IDisposable
{
    Task<BackendHealth> ProbeAsync(CancellationToken ct = default);
}

internal readonly record struct BackendHealth(bool Healthy, string Reason);

public sealed class BackendHealthProbe : IBackendHealthProbe
{
    public const string DefaultBaseUrl = "http://127.0.0.1:31012";

    private const string HealthPath = "/docs/openapi.json";

    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(2);

    private readonly HttpClient _http;

    private string? _lastReason;

    public BackendHealthProbe(string? baseUrl = null)
    {
        _http = new HttpClient
        {
            BaseAddress = new Uri(baseUrl ?? DefaultBaseUrl),
            Timeout     = ProbeTimeout,
        };
    }

    async Task<BackendHealth> IBackendHealthProbe.ProbeAsync(CancellationToken ct)
    {
        long startTicks = Stopwatch.GetTimestamp();
        try
        {
            using HttpResponseMessage response =
                await _http.GetAsync(HealthPath, ct).ConfigureAwait(false);

            double elapsedMs = Stopwatch.GetElapsedTime(startTicks).TotalMilliseconds;
            bool healthy = response.IsSuccessStatusCode;
            string reason = healthy ? "ok" : "http_status";
            Report(healthy, (int)response.StatusCode, reason, elapsedMs);
            return new BackendHealth(healthy, reason);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            double elapsedMs = Stopwatch.GetElapsedTime(startTicks).TotalMilliseconds;
            string reason = ex switch
            {
                TaskCanceledException => "timeout",
                HttpRequestException { InnerException: SocketException { SocketErrorCode: SocketError.ConnectionRefused } } => "refused",
                _ => "unreachable",
            };
            Report(false, 0, reason, elapsedMs);
            return new BackendHealth(false, reason);
        }
    }

    private void Report(bool healthy, int statusCode, string reason, double elapsedMs)
    {
        if (Interlocked.Exchange(ref _lastReason, reason) != reason)
            DeckleAnytypeSource.Log.BackendHealthProbed(healthy, statusCode, reason, elapsedMs);
        else
            HotLoops.AnytypeHealthProbe.Tick();
    }

    public void Dispose() => _http.Dispose();
}
