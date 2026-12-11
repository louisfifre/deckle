using System.Diagnostics;
using System.Diagnostics.Tracing;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;
using Deckle.Diagnostics;

namespace Deckle.Anytype;

public sealed class AnytypeV2Client : IDisposable
{
    private readonly HttpClient _http;
    private readonly AnytypeRequestGate _gate;
    private readonly bool _ownsGate;
    private readonly string _spacePath;
    private readonly IBackendEndpointTrust? _endpointTrust;

    private readonly ApiFailureIncidents _incidents = new();

    private const int MaxRetries = 1;
    private static readonly TimeSpan DefaultBackoff = TimeSpan.FromSeconds(1);

    public string SpaceId { get; }

    public AnytypeV2Client(AnytypeCredentials credentials)
        : this(credentials, endpointTrust: null, handler: null)
    {
    }

    public static AnytypeV2Client CreateForResidentGateway(AnytypeCredentials credentials)
    {
        ArgumentNullException.ThrowIfNull(credentials);
        var endpoint = new Uri(credentials.ApiUrl);
        IBackendEndpointTrust? trust = endpoint.IsLoopback && endpoint.Port == 31012
            ? BackendEndpointTrust.CreateDefault(endpoint)
            : null;
        return new(credentials, trust, handler: null);
    }

    internal AnytypeV2Client(
        AnytypeCredentials credentials,
        IBackendEndpointTrust? endpointTrust,
        HttpMessageHandler? handler,
        AnytypeRequestGate? gate = null)
    {
        ArgumentNullException.ThrowIfNull(credentials);

        _gate = gate ?? new AnytypeRequestGate();
        _ownsGate = gate is null;

        SpaceId = credentials.SpaceId;
        _spacePath = $"/v2/spaces/{AnytypeObjectId.Escape(credentials.SpaceId, nameof(credentials.SpaceId))}";

        _http = handler is null ? new HttpClient() : new HttpClient(handler);
        _http.BaseAddress = new Uri(credentials.ApiUrl);
        _http.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", credentials.ApiKey);
        _endpointTrust = endpointTrust;
    }

    internal async Task<AnytypeV2Response> SendAsync(
        AnytypeV2Request request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        string spacePath = request.SpaceId is null ? _spacePath : $"/v2/spaces/{AnytypeObjectId.Escape(request.SpaceId, nameof(request.SpaceId))}";
        string path = $"{spacePath}/{request.Path}{QueryString(request.Query)}";
        string method = request.Method.Method;

        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            for (int attempt = 0; ; attempt++)
            {
                if (_endpointTrust is not null)
                {
                    BackendEndpointVerdict verdict = _endpointTrust.Inspect();
                    if (verdict != BackendEndpointVerdict.Trusted)
                        throw _incidents.EndpointRefused(method, path, verdict);
                }

                bool traceRequest = DeckleAnytypeSource.Log.IsEnabled(
                    EventLevel.Verbose,
                    (EventKeywords)Keywords.Network);
                long startTicks = traceRequest ? Stopwatch.GetTimestamp() : 0;
                if (traceRequest)
                    DeckleAnytypeSource.Log.ApiRequestStarted(method, path);

                using var message = new HttpRequestMessage(request.Method, path);
                if (request.Body is not null)
                {
                    message.Content = new StringContent(
                        request.Body.ToJsonString(), Encoding.UTF8, "application/json");
                }
                if (request.IfMatch is not null)
                    message.Headers.TryAddWithoutValidation("If-Match", request.IfMatch);
                if (request.IdempotencyKey is not null)
                    message.Headers.TryAddWithoutValidation("Idempotency-Key", request.IdempotencyKey);

                HttpResponseMessage sent;
                try
                {
                    sent = await _http.SendAsync(message, ct).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
                {
                    _incidents.TransportFailed(method, path, ex);
                    throw;
                }
                using HttpResponseMessage response = sent;

                _incidents.Answered();

                int status = (int)response.StatusCode;

                if (response.IsSuccessStatusCode)
                {
                    _incidents.Succeeded();
                    if (traceRequest)
                    {
                        DeckleAnytypeSource.Log.ApiRequestCompleted(
                            method, path, status,
                            Stopwatch.GetElapsedTime(startTicks).TotalMilliseconds);
                    }
                    string json = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                    return new AnytypeV2Response(
                        status,
                        string.IsNullOrWhiteSpace(json) ? null : JsonNode.Parse(json),
                        response.Headers.ETag?.Tag,
                        HeaderValue(response, "Idempotency-Replayed") == "true",
                        int.TryParse(
                            HeaderValue(response, "Ratelimit-Remaining"),
                            NumberStyles.None, CultureInfo.InvariantCulture, out int remaining)
                            ? remaining : null);
                }

                if (attempt < MaxRetries && IsRetryable(response.StatusCode, request.IsReplaySafe))
                {
                    TimeSpan backoff = RetryAfter(response) ?? DefaultBackoff;
                    if (traceRequest)
                    {
                        DeckleAnytypeSource.Log.ApiRequestRetriedDetail(
                            method, path, status, backoff.TotalMilliseconds);
                    }
                    await Task.Delay(backoff, ct).ConfigureAwait(false);
                    continue;
                }

                string errorBody = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                AnytypeV2Exception failure = AnytypeV2Exception.From(
                    method, path, response.StatusCode, errorBody);
                if (failure.IsStaleEtag)
                    _incidents.Superseded(method, path, status, failure.Code);
                else
                    _incidents.Refused(method, path, status, ApiFailureReasons.HttpStatus, failure.Code);
                throw failure;
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private static bool IsRetryable(HttpStatusCode code, bool replaySafe) =>
        code == HttpStatusCode.TooManyRequests
        || (replaySafe && (int)code >= 500);

    internal static readonly TimeSpan MaxBackoff = TimeSpan.FromSeconds(30);

    internal static TimeSpan? RetryAfter(HttpResponseMessage response)
    {
        TimeSpan? wait = RawRetryAfter(response);
        if (wait is not { } w) return null;
        return w < TimeSpan.Zero ? TimeSpan.Zero : w > MaxBackoff ? MaxBackoff : w;
    }

    private static TimeSpan? RawRetryAfter(HttpResponseMessage response)
    {
        RetryConditionHeaderValue? header = response.Headers.RetryAfter;
        if (header?.Delta is { } delta) return delta;
        if (header?.Date is { } date) return date - DateTimeOffset.UtcNow;
        return double.TryParse(
                HeaderValue(response, "Ratelimit-Reset"),
                NumberStyles.Float, CultureInfo.InvariantCulture, out double seconds)
                && double.IsFinite(seconds) && Math.Abs(seconds) < TimeSpan.MaxValue.TotalSeconds
            ? TimeSpan.FromSeconds(seconds)
            : null;
    }

    private static string? HeaderValue(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out IEnumerable<string>? values)
            ? values.FirstOrDefault()
            : null;

    private static string QueryString(IReadOnlyList<KeyValuePair<string, string>>? query)
    {
        if (query is not { Count: > 0 }) return "";
        return "?" + string.Join("&", query.Select(pair =>
            $"{Uri.EscapeDataString(pair.Key)}={Uri.EscapeDataString(pair.Value)}"));
    }

    public void Dispose()
    {
        _http.Dispose();
        if (_ownsGate) _gate.Dispose();
    }
}
