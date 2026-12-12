using System.Globalization;
using System.Net;
using System.Threading.RateLimiting;
using Deckle.Anytype;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Deckle.Anytype.Mcp;

// The one resident Streamable HTTP MCP host, run by the Anytype gateway process
// apart from Deckle (ADR-0008). Kestrel owns HTTP
// framing, request draining and the loopback listener; the official MCP SDK owns
// protocol negotiation and JSON-RPC. Deckle keeps the security boundary around
// both: a present Origin must be local and every request must authenticate with
// the bearer that selects its tool surface.
public sealed class McpHttpHost : IAsyncDisposable
{
    // The gateway's port, shared with the supervisor that recognizes it.
    public const int DefaultPort = GatewayContract.Port;

    public const string EndpointPath = "/mcp";

    // A legitimate tool call is kilobytes. Kestrel rejects anything past 4 MiB
    // before the MCP transport buffers or parses it.
    public const long MaxRequestBodyBytes = 4L * 1024 * 1024;

    private static readonly object ClientProfileKey = new();
    private const string RateLimitPolicy = "authenticated-mcp-client";

    private readonly AnytypeApiClient _api;
    private readonly McpClientTokens _tokens;
    private readonly int _port;
    private readonly McpRequestRateLimit _requestRateLimit;
    private readonly object _stateGate = new();
    private readonly string? _keyFingerprint;

    private WebApplication? _application;
    private Task? _disposeTask;
    private bool _started;

    // Rejections since the last admitted request; requests run concurrently,
    // hence Interlocked.
    private int _rejectedInIncident;

    // keyFingerprint is GatewayKeyFingerprint.Of the API key api was built with;
    // without it the host serves no health answer.
    public McpHttpHost(
        AnytypeApiClient api, McpClientTokens tokens, int port = DefaultPort, string? keyFingerprint = null)
        : this(api, tokens, port, McpRequestRateLimit.Default, keyFingerprint)
    {
    }

    internal McpHttpHost(
        AnytypeApiClient api,
        McpClientTokens tokens,
        int port,
        McpRequestRateLimit requestRateLimit,
        string? keyFingerprint = null)
    {
        ArgumentNullException.ThrowIfNull(api);
        ArgumentNullException.ThrowIfNull(tokens);
        ArgumentNullException.ThrowIfNull(requestRateLimit);
        _api = api;
        _tokens = tokens;
        _port = port;
        _requestRateLimit = requestRateLimit;
        _keyFingerprint = keyFingerprint;
    }

    public string BaseUrl => $"http://127.0.0.1:{_port}{EndpointPath}";

    // Kestrel is fully started before true is returned, so external clients
    // never observe a URL that Deckle has announced but not yet bound.
    public bool Start()
    {
        lock (_stateGate)
        {
            if (_started)
                return true;
            if (_disposeTask is not null)
            {
                DeckleAnytypeMcpSource.Log.HostStartRefused("disposed");
                return false;
            }

            WebApplication application = BuildApplication();
            try
            {
                application.StartAsync().GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                application.DisposeAsync().AsTask().GetAwaiter().GetResult();
                DeckleAnytypeMcpSource.Log.HostStartFailed(_port, ex.GetType().Name, ex.Message);
                return false;
            }

            _application = application;
            _started = true;
        }

        DeckleAnytypeMcpSource.Log.HostStarted();
        DeckleAnytypeMcpSource.Log.HostStartedDetail(BaseUrl);
        return true;
    }

    private WebApplication BuildApplication()
    {
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.Logging.AddProvider(new McpHostLogBridge());
        builder.WebHost.ConfigureKestrel(options =>
        {
            options.AddServerHeader = false;
            options.Limits.MaxRequestBodySize = MaxRequestBodyBytes;
            options.Listen(IPAddress.Loopback, _port, listen =>
            {
                listen.Protocols = HttpProtocols.Http1AndHttp2;
            });
        });

        builder.Services
            .AddMcpServer()
            .WithHttpTransport(options =>
            {
                // Explicit even though SDK v2 defaults to stateless: this is the
                // architecture contract, not an incidental package default.
                options.Stateless = true;
                options.ConfigureSessionOptions = (context, serverOptions, _) =>
                {
                    if (!context.Items.TryGetValue(ClientProfileKey, out object? value)
                        || value is not McpClientProfile client)
                    {
                        throw new InvalidOperationException("The MCP request has no authenticated client profile.");
                    }

                    McpSurfaceProtocolAdapter.Configure(serverOptions, client.Surface.Open(_api));
                    return Task.CompletedTask;
                };
            });
        builder.Services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            // Reached only when the client's wait queue is full: say when to
            // retry, in the header and in words an agent's transcript shows.
            options.OnRejected = async (context, ct) =>
            {
                Reject("rate-limit", StatusCodes.Status429TooManyRequests);
                int retrySeconds = RetryAfterSeconds(context.Lease);
                HttpResponse response = context.HttpContext.Response;
                response.Headers.RetryAfter = retrySeconds.ToString(CultureInfo.InvariantCulture);
                response.ContentType = "text/plain; charset=utf-8";
                await response.WriteAsync(
                    "The Anytype gateway is busy: this client has spent its budget of "
                    + $"{_requestRateLimit.PermitLimit} requests per {_requestRateLimit.Window.TotalSeconds:0} s "
                    + $"and {_requestRateLimit.QueueLimit} more are already waiting. "
                    + $"Retry in {retrySeconds} s.",
                    ct).ConfigureAwait(false);
            };
            options.AddPolicy<string>(RateLimitPolicy, context =>
            {
                if (!context.Items.TryGetValue(ClientProfileKey, out object? value)
                    || value is not McpClientProfile client)
                {
                    return RateLimitPartition.GetNoLimiter("unauthenticated");
                }

                // A token bucket, not a fixed window: a waiting request gets
                // the next permit that comes back instead of sitting out the
                // rest of a minute, and the queue bounds both the wait and what
                // a runaway client can hold open (McpRequestRateLimit).
                return RateLimitPartition.GetTokenBucketLimiter(
                    client.Id,
                    _ => new TokenBucketRateLimiterOptions
                    {
                        AutoReplenishment = true,
                        TokenLimit = _requestRateLimit.PermitLimit,
                        TokensPerPeriod = 1,
                        ReplenishmentPeriod = _requestRateLimit.ReplenishmentInterval,
                        QueueLimit = _requestRateLimit.QueueLimit,
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                    });
            });
        });

        WebApplication application = builder.Build();
        application.Use(ProtectEndpointAsync);
        application.UseRateLimiter();
        application.Use(CloseRejectionIncidentAsync);
        application.MapMcp(EndpointPath).RequireRateLimiting(RateLimitPolicy);
        application.MapGet(GatewayContract.HealthPath, ServeHealth);
        return application;
    }

    // Placed after the rate limiter: a request that reaches it passed every
    // gate, so it closes the rejection incident Reject opened.
    private Task CloseRejectionIncidentAsync(HttpContext context, RequestDelegate next)
    {
        if (context.Items.ContainsKey(ClientProfileKey))
        {
            int rejected = Interlocked.Exchange(ref _rejectedInIncident, 0);
            if (rejected > 0)
                DeckleAnytypeMcpSource.Log.RequestRejectionsEnded(rejected);
        }
        return next(context);
    }

    private async Task ProtectEndpointAsync(HttpContext context, RequestDelegate next)
    {
        if (!string.Equals(context.Request.Path.Value, EndpointPath, StringComparison.Ordinal))
        {
            await next(context).ConfigureAwait(false);
            return;
        }

        // Stateless Streamable HTTP has one request channel. Standalone GET and
        // session DELETE were removed by the 2026-07-28 protocol revision.
        if (!HttpMethods.IsPost(context.Request.Method))
        {
            Reject("method-not-allowed", StatusCodes.Status405MethodNotAllowed);
            context.Response.Headers.Allow = "POST";
            context.Response.StatusCode = StatusCodes.Status405MethodNotAllowed;
            return;
        }

        // Refused on the announced length, the body unread: Kestrel then closes
        // the connection rather than drain it. A client still streaming that
        // body may read a reset instead of this 413; only one that awaits
        // 100-continue is sure to see it (McpHostBugNotes.md).
        if (context.Request.ContentLength is > MaxRequestBodyBytes)
        {
            Reject("body-too-large", StatusCodes.Status413PayloadTooLarge);
            context.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
            return;
        }

        string origin = context.Request.Headers.Origin.ToString();
        if (origin.Length > 0 && !IsLocalOrigin(origin))
        {
            Reject("foreign-origin", StatusCodes.Status403Forbidden);
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        string? bearer = ReadBearer(context.Request.Headers.Authorization.ToString());
        McpClientProfile? client = _tokens.Authenticate(bearer);
        if (client is null)
        {
            Reject(bearer is null ? "missing-bearer" : "unknown-bearer",
                StatusCodes.Status401Unauthorized);
            context.Response.Headers.WWWAuthenticate = "Bearer";
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        context.Items[ClientProfileKey] = client;
        await next(context).ConfigureAwait(false);
    }

    // Open to any local caller, like the port itself, but it answers a browser
    // page nothing: a present Origin must be local, as for /mcp. What it holds is
    // a digest of the key, never the key.
    private IResult ServeHealth(HttpContext context)
    {
        string origin = context.Request.Headers.Origin.ToString();
        if (origin.Length > 0 && !IsLocalOrigin(origin))
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        if (_keyFingerprint is null)
            return Results.NotFound();
        return Results.Json(new Dictionary<string, string>
        {
            [GatewayContract.KeyFingerprintProperty] = _keyFingerprint,
        });
    }

    private static string? ReadBearer(string authorization)
    {
        const string scheme = "Bearer ";
        if (!authorization.StartsWith(scheme, StringComparison.OrdinalIgnoreCase))
            return null;

        string token = authorization[scheme.Length..].Trim();
        return token.Length == 0 ? null : token;
    }

    private static bool IsLocalOrigin(string origin)
    {
        if (!Uri.TryCreate(origin, UriKind.Absolute, out Uri? uri))
            return false;
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            return false;
        return string.Equals(uri.Host, "localhost", StringComparison.OrdinalIgnoreCase)
            || uri.Host == "127.0.0.1";
    }

    // The limiter computes when enough permits will be back for the queue
    // ahead; without that, one replenishment interval. Whole seconds, at least 1.
    private int RetryAfterSeconds(RateLimitLease lease)
    {
        TimeSpan delay = lease.TryGetMetadata(MetadataName.RetryAfter, out TimeSpan advertised)
            && advertised > TimeSpan.Zero
                ? advertised
                : _requestRateLimit.ReplenishmentInterval;
        return (int)Math.Clamp(Math.Ceiling(delay.TotalSeconds), 1, int.MaxValue);
    }

    private void Reject(string reason, int statusCode)
    {
        if (Interlocked.Increment(ref _rejectedInIncident) == 1)
            DeckleAnytypeMcpSource.Log.RequestRejected(reason, statusCode);
        else
            DeckleAnytypeMcpSource.Log.RequestRejectedDetail(reason, statusCode);
    }

    public ValueTask DisposeAsync()
    {
        lock (_stateGate)
        {
            _disposeTask ??= DisposeCoreAsync();
            return new ValueTask(_disposeTask);
        }
    }

    // Stops accepting new requests and positively reports whether every active
    // request drained within the caller's shutdown budget. A false result leaves
    // the application and its AnytypeApiClient alive: process exit may finish the
    // teardown, but Deckle must not dispose the API under a handler still using it.
    public async Task<bool> StopAsync(CancellationToken ct)
    {
        WebApplication? application;
        lock (_stateGate)
            application = _application;

        if (application is null)
            return true;

        try
        {
            await application.StopAsync(ct).ConfigureAwait(false);
            // Kestrel may consume shutdown cancellation and complete normally;
            // an expired caller budget still cannot certify a complete drain.
            if (!ct.IsCancellationRequested)
                return true;
            DeckleAnytypeMcpSource.Log.HostStopFailed("drain_timeout", "", "");
            return false;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            DeckleAnytypeMcpSource.Log.HostStopFailed("drain_timeout", "", "");
            return false;
        }
        catch (Exception ex)
        {
            DeckleAnytypeMcpSource.Log.HostStopFailed("stop_failed", ex.GetType().Name, ex.Message);
            throw;
        }
    }

    private async Task DisposeCoreAsync()
    {
        WebApplication? application = _application;
        if (application is null)
            return;

        bool drained = false;
        try
        {
            // StopAsync first closes the listener, then waits for active requests.
            // The caller owns any outer shutdown budget; the host itself never
            // abandons a tool call and disposes its dependencies underneath it.
            drained = await StopAsync(CancellationToken.None).ConfigureAwait(false);
        }
        finally
        {
            try
            {
                await application.DisposeAsync().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                DeckleAnytypeMcpSource.Log.HostStopFailed("dispose_failed", ex.GetType().Name, ex.Message);
                throw;
            }
            // A failed stop already reported itself; "stopped" would contradict it.
            if (drained)
                DeckleAnytypeMcpSource.Log.HostStopped();
        }
    }
}

internal static class HttpMethods
{
    public static bool IsPost(string method) =>
        string.Equals(method, "POST", StringComparison.OrdinalIgnoreCase);
}
