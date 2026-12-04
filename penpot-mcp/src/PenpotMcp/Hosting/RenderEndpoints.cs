using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using System.Text.Json.Nodes;
using PenpotMcp.Penpot;
using PenpotMcp.Work;

namespace PenpotMcp.Hosting;

/// <summary>
/// What the renderer calls, with its own bearer token (never the Penpot token):
/// GET /render/next asks for a board, POST /render/{job}/result sends its PNG (or, as text/plain,
/// why it failed), and /render/{job}/api/... carries the render page's API calls to Penpot. Those are
/// the three reads of the render page, for the job's file only, while the job is held: the token
/// this server adds never leaves it, and the renderer can read nothing else. The same holds for
/// /render/{job}/assets/by-file-media-id/{id}[/thumbnail], the images of the board: only a media
/// object that a shape of the job's file uses is served.
/// </summary>
public static class RenderEndpoints
{
    public static readonly string[] ProxiedCommands = ["get-team", "get-font-variants", "get-page"];
    private const string CommandPrefix = "main/methods/";

    public static void Map(WebApplication app, RenderQueue queue, string renderToken, HttpClient penpot, string penpotToken)
    {
        var tokenHash = SHA256.HashData(Encoding.UTF8.GetBytes(renderToken));

        app.Use(async (ctx, next) =>
        {
            if (!(ctx.Request.Path.Value ?? "").StartsWith("/render/", StringComparison.Ordinal))
            {
                await next(ctx);
                return;
            }
            const string prefix = "Bearer ";
            var header = ctx.Request.Headers.Authorization.ToString();
            var presented = header.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                ? SHA256.HashData(Encoding.UTF8.GetBytes(header[prefix.Length..].Trim()))
                : new byte[32];
            if (!CryptographicOperations.FixedTimeEquals(presented, tokenHash) || header.Length == 0)
            {
                ctx.Response.Headers.WWWAuthenticate = "Bearer";
                ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return;
            }
            await next(ctx);
        });

        app.MapGet("/render/next", async (HttpContext ctx, int? wait) =>
        {
            var job = await queue.NextAsync(TimeSpan.FromSeconds(Math.Clamp(wait ?? 25, 0, 50)), ctx.RequestAborted);
            return job is null
                ? Results.NoContent()
                : Results.Json(new { id = job.Id, fileId = job.FileId, pageId = job.PageId, objectId = job.ObjectId, board = job.Board });
        });

        app.MapPost("/render/{job:guid}/result", async (HttpContext ctx, Guid job) =>
        {
            using var body = new MemoryStream();
            await ctx.Request.Body.CopyToAsync(body, ctx.RequestAborted);
            var done = ctx.Request.ContentType?.StartsWith("image/png", StringComparison.OrdinalIgnoreCase) == true
                ? queue.Complete(job, body.ToArray())
                : queue.Fail(job, Encoding.UTF8.GetString(body.ToArray()));
            return done ? Results.NoContent() : Results.NotFound();
        });

        var api = new PenpotApi(penpot, penpotToken);
        foreach (var route in new[] { "", "/thumbnail" })
        {
            app.MapGet("/render/{job:guid}/assets/by-file-media-id/{media:guid}" + route, async (HttpContext ctx, Guid job, Guid media) =>
            {
                var held = queue.Taken(job);
                if (held is null) return Results.NotFound();
                try
                {
                    if (!UsesMedia(await api.GetFileAsync(held.FileId, ctx.RequestAborted), media)) return Results.NotFound();
                }
                catch (PenpotApiException)
                {
                    return Results.NotFound();
                }

                using var request = new HttpRequestMessage(HttpMethod.Get, $"assets/by-file-media-id/{media}{route}");
                request.Headers.Authorization = new AuthenticationHeaderValue("Token", penpotToken);
                using var response = await penpot.SendAsync(request, ctx.RequestAborted);
                if (!response.IsSuccessStatusCode) return Results.NotFound();
                var bytes = await response.Content.ReadAsByteArrayAsync(ctx.RequestAborted);
                return Results.Bytes(bytes, response.Content.Headers.ContentType?.ToString() ?? "application/octet-stream");
            });
        }

        app.Map("/render/{job:guid}/api/{**rest}", async (HttpContext ctx, Guid job, string rest) =>
        {
            var held = queue.Taken(job);
            if (held is null) return Results.NotFound();
            var command = rest.StartsWith(CommandPrefix, StringComparison.Ordinal) ? rest[CommandPrefix.Length..] : "";
            if (!ProxiedCommands.Contains(command)) return Results.StatusCode(StatusCodes.Status403Forbidden);
            var fileId = ctx.Request.Query["file-id"].ToString();
            if (!Guid.TryParse(fileId, out var asked) || asked != held.FileId) return Results.StatusCode(StatusCodes.Status403Forbidden);

            using var request = new HttpRequestMessage(new HttpMethod(ctx.Request.Method), "api/" + rest + ctx.Request.QueryString);
            request.Headers.Authorization = new AuthenticationHeaderValue("Token", penpotToken);
            foreach (var accept in ctx.Request.Headers.Accept) request.Headers.TryAddWithoutValidation("Accept", accept);
            if (ctx.Request.ContentLength > 0 || ctx.Request.Headers.TransferEncoding.Count > 0)
            {
                using var body = new MemoryStream();
                await ctx.Request.Body.CopyToAsync(body, ctx.RequestAborted);
                request.Content = new ByteArrayContent(body.ToArray());
                if (ctx.Request.ContentType is { } type) request.Content.Headers.TryAddWithoutValidation("Content-Type", type);
            }
            using var response = await penpot.SendAsync(request, ctx.RequestAborted);
            ctx.Response.StatusCode = (int)response.StatusCode;
            ctx.Response.ContentType = response.Content.Headers.ContentType?.ToString();
            await ctx.Response.Body.WriteAsync(await response.Content.ReadAsByteArrayAsync(ctx.RequestAborted), ctx.RequestAborted);
            return Results.Empty;
        });
    }

    private static bool UsesMedia(PenpotFile file, Guid media)
    {
        var id = media.ToString();
        return file.Pages.Any(page => file.Objects(page.Id).Values.Any(shape => Refers(shape, id)))
               || Refers(file.Components, id);
    }

    private static bool Refers(JsonNode? node, string id) => node switch
    {
        JsonObject o => o.Any(kv => (kv.Key is "fillImage" or "metadata" && string.Equals(Workspace.Str(kv.Value?["id"]), id, StringComparison.OrdinalIgnoreCase))
                                    || Refers(kv.Value, id)),
        JsonArray a => a.Any(item => Refers(item, id)),
        _ => false,
    };
}
