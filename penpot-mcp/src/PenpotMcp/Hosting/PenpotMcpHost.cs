using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PenpotMcp.Penpot;
using PenpotMcp.Tools;
using PenpotMcp.Work;

namespace PenpotMcp.Hosting;

public static class PenpotMcpHost
{
    public const string EndpointPath = "/mcp";
    public const string DefaultUrl = "http://0.0.0.0:8080";
    private static readonly object ProfileKey = new();

    /// <param name="urls">Overrides the listening address (tests); otherwise ASPNETCORE_URLS, otherwise port 8080 on every interface.</param>
    /// <param name="penpotHandler">The HTTP handler that reaches Penpot; tests put an in-memory Penpot here.</param>
    public static WebApplication Build(
        string[] args, PenpotMcpSettings settings, HttpMessageHandler? penpotHandler = null,
        IBoardImages? images = null, string? urls = null)
    {
        var builder = WebApplication.CreateSlimBuilder(args);
        if (urls is not null) builder.WebHost.UseUrls(urls);
        else if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ASPNETCORE_URLS"))) builder.WebHost.UseUrls(DefaultUrl);
        builder.WebHost.ConfigureKestrel(o => o.AddServerHeader = false);

        var http = penpotHandler is null ? new HttpClient() : new HttpClient(penpotHandler, disposeHandler: false);
        http.BaseAddress = new Uri(settings.BaseUrl.TrimEnd('/') + "/");
        var renderQueue = settings.RenderToken is null ? null : images as RenderQueue ?? new RenderQueue();
        var context = new ToolContext(new PenpotApi(http, settings.PenpotToken), images ?? (IBoardImages?)renderQueue ?? new NotProvenBoardImages(),
            settings.DrawThroughApi, settings.ExportThroughApi || renderQueue is not null);
        var instructions = Instructions.For(settings.DrawThroughApi, context.ExportThroughApi);

        builder.Services
            .AddMcpServer()
            .WithHttpTransport(options =>
            {
                options.Stateless = true;
                options.ConfigureSessionOptions = (httpContext, serverOptions, _) =>
                {
                    if (!httpContext.Items.TryGetValue(ProfileKey, out var value) || value is not ClientProfile profile)
                        throw new InvalidOperationException("The MCP request has no authenticated profile.");
                    var logger = httpContext.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("PenpotMcp.Tools");
                    McpProtocolAdapter.Configure(serverOptions, profile, ToolCatalog.Build(profile, context), instructions, logger);
                    return Task.CompletedTask;
                };
            });

        var app = builder.Build();
        var sessionHash = Hash(settings.SessionToken);
        var managerHash = Hash(settings.ManagerToken);
        app.Use(async (ctx, next) =>
        {
            if (!string.Equals(ctx.Request.Path.Value, EndpointPath, StringComparison.Ordinal))
            {
                await next(ctx);
                return;
            }
            if (!HttpMethods.IsPost(ctx.Request.Method))
            {
                ctx.Response.Headers.Allow = "POST";
                ctx.Response.StatusCode = StatusCodes.Status405MethodNotAllowed;
                return;
            }
            var profile = Authenticate(ctx.Request.Headers.Authorization.ToString(), sessionHash, managerHash);
            if (profile is null)
            {
                ctx.Response.Headers.WWWAuthenticate = "Bearer";
                ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return;
            }
            ctx.Items[ProfileKey] = profile.Value;
            await next(ctx);
        });
        if (renderQueue is not null) RenderEndpoints.Map(app, renderQueue, settings.RenderToken!, http, settings.PenpotToken);
        app.MapMcp(EndpointPath);
        app.MapGet("/health", () => Results.Json(new { status = "ok" }));
        return app;
    }

    private static byte[] Hash(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));

    /// <summary>Both hashes are always compared, in constant time.</summary>
    private static ClientProfile? Authenticate(string header, byte[] sessionHash, byte[] managerHash)
    {
        const string prefix = "Bearer ";
        if (!header.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return null;
        var presented = Hash(header[prefix.Length..].Trim());
        var isSession = CryptographicOperations.FixedTimeEquals(presented, sessionHash);
        var isManager = CryptographicOperations.FixedTimeEquals(presented, managerHash);
        return isManager ? ClientProfile.Manager : isSession ? ClientProfile.Session : null;
    }
}
