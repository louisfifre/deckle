using System.Text.Json.Nodes;

namespace Deckle.Anytype.Mcp;

public sealed record ToolDescriptor(
    string Name,
    string Description,
    JsonObject InputSchema,
    Func<JsonObject?, CancellationToken, Task<ToolOutput>> Handler,
    ToolExecutionContract Execution)
{
    public ToolDescriptor(
        string name,
        string description,
        JsonObject inputSchema,
        Func<JsonObject?, CancellationToken, Task<string>> handler,
        ToolExecutionContract execution)
        : this(
            name,
            description,
            inputSchema,
            async (arguments, ct) => new ToolOutput(
                await handler(arguments, ct).ConfigureAwait(false)),
            execution)
    {
    }

    public JsonObject? OutputSchema { get; init; }
}

public sealed record ToolOutput(string Text, JsonNode? StructuredContent = null);
