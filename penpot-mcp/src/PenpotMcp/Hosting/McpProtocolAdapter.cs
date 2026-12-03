using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using PenpotMcp.Tools;
using PenpotMcp.Work;

namespace PenpotMcp.Hosting;

/// <summary>Hands the descriptors of the request's profile to the SDK; logs one line per call, never arguments or results.</summary>
public static class McpProtocolAdapter
{
    public const string ServerName = "penpot-mcp";
    private const string ServerVersion = "0.1.0";

    public static void Configure(
        McpServerOptions options, ClientProfile profile, IReadOnlyList<ToolDescriptor> tools, string instructions, ILogger logger)
    {
        var byName = tools.ToDictionary(t => t.Name, StringComparer.Ordinal);
        options.ServerInfo = new Implementation { Name = ServerName, Title = "Penpot designs (not validated by Louis yet)", Version = ServerVersion };
        options.ServerInstructions = instructions;
        options.Handlers.ListToolsHandler = (_, _) => ValueTask.FromResult(new ListToolsResult
        {
            Tools = tools.Select(ToProtocolTool).ToList(),
        });
        options.Handlers.CallToolHandler = (request, ct) => CallAsync(profile, byName, request, logger, ct);
    }

    private static Tool ToProtocolTool(ToolDescriptor d) => new()
    {
        Name = d.Name,
        Description = d.Description,
        InputSchema = JsonSerializer.SerializeToElement(d.InputSchema),
        Annotations = new ToolAnnotations { ReadOnlyHint = d.ReadOnly, DestructiveHint = d.Destructive },
    };

    private static async ValueTask<CallToolResult> CallAsync(
        ClientProfile profile, IReadOnlyDictionary<string, ToolDescriptor> tools,
        RequestContext<CallToolRequestParams> request, ILogger logger, CancellationToken ct)
    {
        var started = Stopwatch.GetTimestamp();
        var name = request.Params?.Name;
        ToolDescriptor? tool = null;
        if (name is null || !tools.TryGetValue(name, out tool))
        {
            logger.LogInformation("tool {Tool} profile {Profile} outcome {Outcome} in {Ms} ms", "unknown", profile, "unknown_tool", 0);
            throw new McpProtocolException("Unknown tool « " + name + " »: use " + string.Join(", ", tools.Keys) + ".", McpErrorCode.InvalidParams);
        }

        var outcome = "failed";
        try
        {
            var args = new JsonObject();
            if (request.Params!.Arguments is { } given)
                foreach (var (key, value) in given) args[key] = JsonNode.Parse(value.GetRawText());
            var allowed = ((JsonObject)tool.InputSchema["properties"]!).Select(p => p.Key).ToHashSet();
            var unknown = args.Select(p => p.Key).Where(k => !allowed.Contains(k)).ToList();
            if (unknown.Count > 0)
            {
                outcome = "input_rejected";
                return Error($"Unknown parameters {string.Join(", ", unknown.Select(u => $"« {u} »"))}: use {string.Join(", ", allowed)}.");
            }

            var output = await tool.Handler(args, ct).ConfigureAwait(false);
            outcome = "completed";
            var content = new List<ContentBlock> { new TextContentBlock { Text = output.Text } };
            foreach (var png in output.Images ?? [])
                content.Add(ImageContentBlock.FromBytes(png, "image/png"));
            return new CallToolResult { Content = content };
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            outcome = "cancelled";
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning("tool {Tool} failed with {Exception}", tool.Name, ex.GetType().Name);
            return Error(ex.Message);
        }
        finally
        {
            logger.LogInformation("tool {Tool} profile {Profile} outcome {Outcome} in {Ms} ms",
                tool.Name, profile, outcome, (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        }
    }

    private static CallToolResult Error(string message) =>
        new() { Content = [new TextContentBlock { Text = message }], IsError = true };
}
