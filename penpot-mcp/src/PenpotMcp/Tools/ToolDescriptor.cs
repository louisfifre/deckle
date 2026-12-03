using System.Text.Json.Nodes;

namespace PenpotMcp.Tools;

/// <summary>What a handler answers: text, then optionally PNG images (image content blocks).</summary>
public sealed record ToolOutput(string Text, IReadOnlyList<byte[]>? Images = null);

/// <summary>One MCP tool: name, description, input schema (additionalProperties false), handler and hints.</summary>
public sealed record ToolDescriptor(
    string Name,
    string Description,
    JsonObject InputSchema,
    Func<JsonObject, CancellationToken, Task<ToolOutput>> Handler,
    bool ReadOnly,
    bool Destructive = false);
