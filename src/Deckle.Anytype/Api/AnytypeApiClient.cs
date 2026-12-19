using System.Diagnostics;
using System.Diagnostics.Tracing;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;
using Deckle.Core;
using Deckle.Diagnostics;

namespace Deckle.Anytype;

public sealed partial class AnytypeApiClient : IDisposable
{
    private enum RequestReplaySafety { Unsafe, Safe }

    private readonly HttpClient _http;
    private readonly AnytypeRequestGate _gate = new();
    private readonly string _spacePath;
    private readonly SpaceWriteLock _writeLock;
    private readonly IBackendEndpointTrust? _endpointTrust;
    private readonly Lazy<AnytypeV2Client> _v2;

    private readonly ApiFailureIncidents _incidents = new();

    private const int MaxRetries = 1;
    private static readonly TimeSpan DefaultBackoff = TimeSpan.FromSeconds(1);

    public string SpaceId { get; }

    public AnytypeApiClient(AnytypeCredentials credentials)
        : this(credentials, endpointTrust: null)
    {
    }

    public static AnytypeApiClient CreateForResidentGateway(AnytypeCredentials credentials)
    {
        ArgumentNullException.ThrowIfNull(credentials);
        var endpoint = new Uri(credentials.ApiUrl);
        IBackendEndpointTrust? trust = endpoint.IsLoopback && endpoint.Port == 31012
            ? BackendEndpointTrust.CreateDefault(endpoint)
            : null;
        return new(credentials, trust);
    }

    internal AnytypeApiClient(
        AnytypeCredentials credentials,
        IBackendEndpointTrust? endpointTrust)
        : this(credentials, endpointTrust, handler: null)
    {
    }

    internal AnytypeApiClient(
        AnytypeCredentials credentials,
        IBackendEndpointTrust? endpointTrust,
        HttpMessageHandler? handler)
    {
        ArgumentNullException.ThrowIfNull(credentials);

        SpaceId = credentials.SpaceId;
        _spacePath = $"/v1/spaces/{AnytypeObjectId.Escape(credentials.SpaceId, nameof(credentials.SpaceId))}";

        _http = handler is null ? new HttpClient() : new HttpClient(handler);
        _http.BaseAddress = new Uri(credentials.ApiUrl);
        _http.DefaultRequestHeaders.Add("Anytype-Version", credentials.ApiVersion);
        _http.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", credentials.ApiKey);
        _endpointTrust = endpointTrust;

        _writeLock = new SpaceWriteLock(AppPaths.GetModuleDirectory("anytype"));

        _v2 = new Lazy<AnytypeV2Client>(
            () => new AnytypeV2Client(credentials, endpointTrust, handler, _gate));
    }

    public AnytypeV2Client V2 => _v2.Value;

    public Task<IDisposable> AcquireWriteScopeAsync(
        string operation, string target, CancellationToken ct = default)
        => _writeLock.AcquireAsync(operation, target, ct);

    public Task<JsonObject> GetObjectAsync(string id, CancellationToken ct = default) =>
        GetObjectAsync(SpaceId, id, ct);

    public async Task<JsonObject> GetObjectAsync(
        string spaceId, string id, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(spaceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(id);

        JsonObject root = await SendAsync(
                HttpMethod.Get, $"{SpacePath(spaceId)}/objects/{AnytypeObjectId.Segment(id, nameof(id))}", null, ct,
                replaySafety: RequestReplaySafety.Safe)
            .ConfigureAwait(false);
        return Inner(root, "object");
    }

    public Task<JsonObject> SearchAsync(
        string query,
        IReadOnlyList<string>? typeKeys = null,
        int offset = 0,
        int limit = 20,
        CancellationToken ct = default) =>
        SearchAsync(SpaceId, query, typeKeys, offset, limit, ct);

    public async Task<JsonObject> SearchAsync(
        string spaceId,
        string query,
        IReadOnlyList<string>? typeKeys = null,
        int offset = 0,
        int limit = 20,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(spaceId);
        if (offset < 0) throw new ArgumentOutOfRangeException(nameof(offset));
        if (limit is < 1 or > SearchPageMax) throw new ArgumentOutOfRangeException(nameof(limit));

        var body = new JsonObject { ["query"] = query };
        if (typeKeys is { Count: > 0 })
        {
            var arr = new JsonArray();
            foreach (string key in typeKeys) arr.Add(key);
            body["types"] = arr;
        }

        string path = $"{SpacePath(spaceId)}/search?offset={offset}&limit={limit}";
        return await SendAsync(
                HttpMethod.Post, path, body, ct,
                replaySafety: RequestReplaySafety.Safe)
            .ConfigureAwait(false);
    }

    public const int SearchPageMax = 1000;

    public async Task<JsonObject> ListObjectsAsync(
        string spaceId,
        int offset = 0,
        int limit = 1000,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(spaceId);
        if (offset < 0) throw new ArgumentOutOfRangeException(nameof(offset));
        if (limit is < 1 or > 1000) throw new ArgumentOutOfRangeException(nameof(limit));

        string path = $"{SpacePath(spaceId)}/objects?offset={offset}&limit={limit}";
        return await SendAsync(
            HttpMethod.Get, path, null, ct, replaySafety: RequestReplaySafety.Safe).ConfigureAwait(false);
    }

    public Task<JsonObject> CreateObjectAsync(JsonObject payload, CancellationToken ct = default) =>
        CreateObjectAsync(SpaceId, payload, ct);

    public async Task<JsonObject> CreateObjectAsync(
        string spaceId, JsonObject payload, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(spaceId);
        ArgumentNullException.ThrowIfNull(payload);
        JsonObject root = await SendAsync(
                HttpMethod.Post, $"{SpacePath(spaceId)}/objects", payload, ct)
            .ConfigureAwait(false);
        return Inner(root, "object");
    }

    public Task<JsonObject> UpdateObjectAsync(
        string id, JsonObject payload, CancellationToken ct = default) =>
        UpdateObjectAsync(SpaceId, id, payload, ct);

    public async Task<JsonObject> UpdateObjectAsync(
        string spaceId, string id, JsonObject payload, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(spaceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(payload);
        JsonObject root = await SendAsync(
                HttpMethod.Patch, $"{SpacePath(spaceId)}/objects/{AnytypeObjectId.Segment(id, nameof(id))}", payload, ct,
                replaySafety: RequestReplaySafety.Safe)
            .ConfigureAwait(false);
        return Inner(root, "object");
    }

    public Task<JsonObject> DeleteObjectAsync(string id, CancellationToken ct = default) =>
        DeleteObjectAsync(SpaceId, id, ct);

    public async Task<JsonObject> DeleteObjectAsync(
        string spaceId, string id, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(spaceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        JsonObject root = await SendAsync(
                HttpMethod.Delete, $"{SpacePath(spaceId)}/objects/{AnytypeObjectId.Segment(id, nameof(id))}", null, ct)
            .ConfigureAwait(false);
        return root["object"] as JsonObject ?? root;
    }

    public async Task<JsonObject> ListPropertiesAsync(
        int offset = 0, int limit = 100, CancellationToken ct = default)
    {
        string path = $"{_spacePath}/properties?offset={offset}&limit={limit}";
        return await SendAsync(
            HttpMethod.Get, path, null, ct, replaySafety: RequestReplaySafety.Safe).ConfigureAwait(false);
    }

    public async Task<JsonObject> ListPropertyTagsAsync(
        string propertyId, int offset = 0, int limit = 100, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(propertyId);
        string path = $"{_spacePath}/properties/{AnytypeObjectId.Escape(propertyId, nameof(propertyId))}/tags?offset={offset}&limit={limit}";
        return await SendAsync(
            HttpMethod.Get, path, null, ct, replaySafety: RequestReplaySafety.Safe).ConfigureAwait(false);
    }

    public Task AddToCollectionAsync(
        string collectionId,
        IReadOnlyList<string> objectIds,
        CancellationToken ct = default) =>
        AddToCollectionAsync(SpaceId, collectionId, objectIds, ct);

    public async Task AddToCollectionAsync(
        string spaceId,
        string collectionId,
        IReadOnlyList<string> objectIds,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(spaceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(collectionId);
        ArgumentNullException.ThrowIfNull(objectIds);
        if (objectIds.Count == 0)
            throw new ArgumentException("At least one object id is required.", nameof(objectIds));

        var arr = new JsonArray();
        foreach (string objectId in objectIds)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(objectId);
            arr.Add(objectId);
        }
        var body = new JsonObject { ["objects"] = arr };

        await SendAsync(
            HttpMethod.Post,
            $"{SpacePath(spaceId)}/lists/{AnytypeObjectId.Segment(collectionId, nameof(collectionId))}/objects",
            body,
            ct,
            parseBody: false).ConfigureAwait(false);
    }

    public Task RemoveFromCollectionAsync(
        string collectionId,
        string objectId,
        CancellationToken ct = default) =>
        RemoveFromCollectionAsync(SpaceId, collectionId, objectId, ct);

    public async Task RemoveFromCollectionAsync(
        string spaceId,
        string collectionId,
        string objectId,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(spaceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(collectionId);
        ArgumentException.ThrowIfNullOrWhiteSpace(objectId);

        await SendAsync(
            HttpMethod.Delete,
            $"{SpacePath(spaceId)}/lists/{AnytypeObjectId.Segment(collectionId, nameof(collectionId))}/objects/{AnytypeObjectId.Segment(objectId, nameof(objectId))}",
            null,
            ct,
            parseBody: false).ConfigureAwait(false);
    }

    private Task<JsonObject> SendAsync(
        HttpMethod method,
        string path,
        JsonObject? body,
        CancellationToken ct,
        bool parseBody = true,
        RequestReplaySafety replaySafety = RequestReplaySafety.Unsafe) =>
        SendContentAsync(
            method,
            path,
            body is null
                ? null
                : () => new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
            ct,
            parseBody,
            replaySafety);

    private async Task<JsonObject> SendContentAsync(
        HttpMethod method,
        string path,
        Func<HttpContent>? content,
        CancellationToken ct,
        bool parseBody = true,
        RequestReplaySafety replaySafety = RequestReplaySafety.Unsafe)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            for (int attempt = 0; ; attempt++)
            {
                if (_endpointTrust is not null)
                {
                    BackendEndpointVerdict verdict = _endpointTrust.Inspect();
                    if (verdict != BackendEndpointVerdict.Trusted)
                        throw _incidents.EndpointRefused(method.Method, path, verdict);
                }

                bool traceRequest = DeckleAnytypeSource.Log.IsEnabled(
                    EventLevel.Verbose,
                    (EventKeywords)Keywords.Network);
                long startTicks = traceRequest ? Stopwatch.GetTimestamp() : 0;
                if (traceRequest)
                    DeckleAnytypeSource.Log.ApiRequestStarted(method.Method, path);

                using var request = new HttpRequestMessage(method, path);
                if (content is not null) request.Content = content();

                HttpResponseMessage sent;
                try
                {
                    sent = await _http.SendAsync(request, ct).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
                {
                    _incidents.TransportFailed(method.Method, path, ex);
                    throw;
                }
                using HttpResponseMessage response = sent;

                _incidents.Answered();

                double elapsedMs = traceRequest
                    ? Stopwatch.GetElapsedTime(startTicks).TotalMilliseconds
                    : 0;
                int status = (int)response.StatusCode;

                if (response.IsSuccessStatusCode)
                {
                    _incidents.Succeeded();
                    if (traceRequest)
                        DeckleAnytypeSource.Log.ApiRequestCompleted(method.Method, path, status, elapsedMs);
                    if (!parseBody) return new JsonObject();
                    string json = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                    return ParseRoot(json);
                }

                if (attempt < MaxRetries && IsRetryable(response.StatusCode, replaySafety))
                {
                    TimeSpan backoff = RetryAfter(response) ?? DefaultBackoff;
                    if (traceRequest)
                    {
                        DeckleAnytypeSource.Log.ApiRequestRetriedDetail(
                            method.Method, path, status, backoff.TotalMilliseconds);
                    }
                    await Task.Delay(backoff, ct).ConfigureAwait(false);
                    continue;
                }

                string errorBody = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                _incidents.Refused(method.Method, path, status, ApiFailureReasons.HttpStatus, null);
                throw new HttpRequestException(
                    $"Anytype API {method.Method} {path} failed with {status}: {Excerpt(errorBody)}",
                    null, response.StatusCode);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private static bool IsRetryable(HttpStatusCode code, RequestReplaySafety replaySafety) =>
        code == HttpStatusCode.TooManyRequests
        || (replaySafety == RequestReplaySafety.Safe && (int)code >= 500);

    private static TimeSpan? RetryAfter(HttpResponseMessage response)
    {
        RetryConditionHeaderValue? header = response.Headers.RetryAfter;
        if (header is null) return null;
        if (header.Delta is { } delta) return delta;
        if (header.Date is { } date)
        {
            TimeSpan delay = date - DateTimeOffset.UtcNow;
            return delay > TimeSpan.Zero ? delay : TimeSpan.Zero;
        }
        return null;
    }

    private static JsonObject ParseRoot(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new JsonObject();
        return JsonNode.Parse(json) as JsonObject
            ?? throw new HttpRequestException("Anytype API returned a non-object JSON root.");
    }

    private static JsonObject Inner(JsonObject root, string key)
    {
        return root[key] as JsonObject
            ?? throw new HttpRequestException($"Anytype API response is missing the \"{key}\" node.");
    }

    private static string Excerpt(string text)
    {
        text = text.Replace('\n', ' ').Replace('\r', ' ');
        return text.Length > 200 ? text[..200] + "…" : text;
    }

    public void Dispose()
    {
        if (_v2.IsValueCreated) _v2.Value.Dispose();
        _http.Dispose();
        _gate.Dispose();
    }
}
