using System.Net;
using System.Text;
using System.Text.Json;
using Deckle.TestSupport;
using Xunit;

namespace Deckle.Llm.Tests;

// The body an HTTP engine sends for a reasoning level, read by a loopback
// server standing in for the provider at the endpoint the engine is bound to.
[Trait("Category", "integration")]
public sealed class ReasoningOnTheWireTests
{
    const string ChatAnswer =
        """{"choices":[{"message":{"content":"ok"},"finish_reason":"stop"}],"usage":{"prompt_tokens":1,"completion_tokens":1}}""";
    const string GenerateAnswer = """{"response":"ok","done_reason":"stop"}""";

    static GenerationRequest Request(ReasoningLevel? level) =>
        new(Model: "m", SystemPrompt: "s", UserText: "t", Label: "test", Reasoning: level);

    // The local engines drop the level on purpose: each local model honours a
    // different subset of the field, so the model's own default runs.
    [Theory]
    [InlineData(null)]
    [InlineData(ReasoningLevel.Off)]
    [InlineData(ReasoningLevel.Medium)]
    public void ChatCompletionsDropsTheLevel(ReasoningLevel? level)
    {
        using var body = Capture(ChatAnswer, prefix =>
            new OpenAiCompatibleEngine(prefix, () => null).Generate(Request(level), CancellationToken.None));

        Assert.False(body.RootElement.TryGetProperty("reasoning_effort", out _));
        Assert.False(body.RootElement.TryGetProperty("reasoning", out _));
    }

    [Fact]
    public void OllamaRawModeDropsTheLevel()
    {
        using var body = Capture(GenerateAnswer, prefix =>
            new OllamaEngine(prefix + "api/generate").Generate(Request(ReasoningLevel.Medium), CancellationToken.None));

        Assert.False(body.RootElement.TryGetProperty("think", out _));
        Assert.False(body.RootElement.TryGetProperty("reasoning_effort", out _));
    }

    const string Schema = """{"type":"object","properties":{"a":{"type":"string"}},"required":["a"],"additionalProperties":false}""";

    static GenerationRequest Structured(bool asked) =>
        new(Model: "m", SystemPrompt: "s", UserText: "t", Label: "test",
            JsonSchema: asked ? Schema : null, MaxOutputTokens: asked ? 300 : null);

    // The schema must reach the server as a JSON object, not as a string
    // holding JSON, which neither server would read as a schema.
    [Fact]
    public void OllamaRawModeSendsTheSchemaAsAnObjectAndTheCapAsNumPredict()
    {
        using var body = Capture(GenerateAnswer, prefix =>
            new OllamaEngine(prefix + "api/generate").Generate(Structured(true), CancellationToken.None));

        JsonElement format = body.RootElement.GetProperty("format");
        Assert.Equal(JsonValueKind.Object, format.ValueKind);
        Assert.Equal("object", format.GetProperty("type").GetString());
        Assert.Equal(300, body.RootElement.GetProperty("options").GetProperty("num_predict").GetInt32());
    }

    [Fact]
    public void OllamaRawModeWithoutSchemaNorCapSendsNeitherFormatNorNumPredict()
    {
        using var body = Capture(GenerateAnswer, prefix =>
            new OllamaEngine(prefix + "api/generate").Generate(Structured(false), CancellationToken.None));

        Assert.False(body.RootElement.TryGetProperty("format", out _));
        Assert.False(body.RootElement.TryGetProperty("options", out var options)
                     && options.TryGetProperty("num_predict", out _));
    }

    [Fact]
    public void ChatCompletionsSendsTheSchemaAsAnObjectAndTheCapAsMaxTokens()
    {
        using var body = Capture(ChatAnswer, prefix =>
            new OpenAiCompatibleEngine(prefix, () => null).Generate(Structured(true), CancellationToken.None));

        JsonElement format = body.RootElement.GetProperty("response_format");
        Assert.Equal("json_schema", format.GetProperty("type").GetString());
        JsonElement wrapper = format.GetProperty("json_schema");
        Assert.Equal("reply", wrapper.GetProperty("name").GetString());
        Assert.True(wrapper.GetProperty("strict").GetBoolean());
        Assert.Equal(JsonValueKind.Object, wrapper.GetProperty("schema").ValueKind);
        Assert.Equal("object", wrapper.GetProperty("schema").GetProperty("type").GetString());
        Assert.Equal(300, body.RootElement.GetProperty("max_tokens").GetInt32());
    }

    [Fact]
    public void ChatCompletionsWithoutSchemaNorCapSendsNeitherResponseFormatNorMaxTokens()
    {
        using var body = Capture(ChatAnswer, prefix =>
            new OpenAiCompatibleEngine(prefix, () => null).Generate(Structured(false), CancellationToken.None));

        Assert.False(body.RootElement.TryGetProperty("response_format", out _));
        Assert.False(body.RootElement.TryGetProperty("max_tokens", out _));
    }

    // Runs the engine against a loopback server that answers its one request
    // with `answer`, and returns the JSON body the engine sent.
    static JsonDocument Capture(string answer, Action<string> callEngine)
    {
        using var lease = LoopbackHttpListenerLease.Start();
        var served = Task.Run(() =>
        {
            HttpListenerContext context = lease.Listener.GetContext();
            using var reader = new StreamReader(context.Request.InputStream, Encoding.UTF8);
            string sent = reader.ReadToEnd();
            byte[] bytes = Encoding.UTF8.GetBytes(answer);
            context.Response.ContentType = "application/json";
            context.Response.OutputStream.Write(bytes);
            context.Response.Close();
            return sent;
        });

        callEngine(lease.Prefix);
        return JsonDocument.Parse(served.GetAwaiter().GetResult());
    }
}
