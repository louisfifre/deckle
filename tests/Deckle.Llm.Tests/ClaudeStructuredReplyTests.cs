using Anthropic.Models.Messages;
using Xunit;

namespace Deckle.Llm.Tests;

// What the Messages API is sent for a schema and an output cap, read without
// a network call.
[Trait("Category", "unit")]
public sealed class ClaudeStructuredReplyTests
{
    const string Schema = """{"type":"object","properties":{"a":{"type":"string"}},"required":["a"],"additionalProperties":false}""";

    static MessageCreateParams Build(string? schema, int? cap)
    {
        var request = new GenerationRequest(
            Model: "claude-sonnet-5-5", SystemPrompt: "prompt", UserText: "text", Label: "test",
            JsonSchema: schema, MaxOutputTokens: cap);
        return ClaudeEngine.BuildParameters(request, ClaudeEngine.ReasoningFor(request.Model, request.Reasoning));
    }

    [Fact]
    public void TheSchemaTravelsInTheOutputFormat()
    {
        MessageCreateParams parameters = Build(Schema, null);

        JsonOutputFormat format = Assert.IsType<JsonOutputFormat>(parameters.OutputConfig!.Format);
        Assert.Equal("object", format.Schema["type"].GetString());
        Assert.Equal("a", format.Schema["required"][0].GetString());
        Assert.False(format.Schema["additionalProperties"].GetBoolean());
        Assert.NotNull(parameters.OutputConfig.Effort);
    }

    [Fact]
    public void TheRequestsCapReplacesTheDefaultCap()
    {
        Assert.Equal(2048, Build(Schema, 2048).MaxTokens);
    }

    [Fact]
    public void WithoutSchemaNorCapTheRequestCarriesNoFormatAndTheDefaultCap()
    {
        MessageCreateParams parameters = Build(null, null);

        Assert.Null(parameters.OutputConfig!.Format);
        Assert.Equal(16_000, parameters.MaxTokens);
    }
}
