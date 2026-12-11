using System.Diagnostics.Tracing;
using System.Net.Http;
using System.Net.Sockets;
using Deckle.Llm;
using Deckle.Llm.Rewrite;
using Deckle.TestSupport;
using Xunit;

namespace Deckle.Llm.Rewrite.Tests;

// The overlay card is whatever UserFeedbackEmitted carries on Deckle-Llm, so
// the test reads it there, the same place HudFeedbackSink does.
[Collection(LlmRewriteObservabilityCollection.Name)]
[Trait("Category", "observability")]
public sealed class RewriteServiceFeedbackTests
{
    static readonly LlmProvider Ollama = new()
    {
        Id = "ollama", Name = "Ollama", Kind = LlmProviderKind.Ollama,
        Endpoint = "http://localhost:11434/api/generate",
    };

    static readonly RewriteProfile Profile = new()
    {
        Name = "Lissage", ProviderId = "ollama", Model = "mistral-small3.2",
    };

    [Fact]
    public void EngineFailureFeedbackNamesTheProviderAndItsAddress()
    {
        var refused = new HttpRequestException(
            HttpRequestError.ConnectionError,
            "No connection could be made because the target machine actively refused it.",
            new SocketException((int)SocketError.ConnectionRefused));
        var service = new RewriteService(
            new SingleEngine("ollama", new ThrowingEngine(refused)),
            id => id == Ollama.Id ? Ollama : null);
        using var listener = new TestEventListener("Deckle-Llm");

        GenerationResult result = service.Rewrite("euh bonjour", Profile);

        Assert.Null(result.Text);
        Assert.Contains(
            Feedback(listener),
            f => f.Title == "Rewriter unavailable"
              && f.Body == "Ollama is not answering at localhost:11434. Raw transcript copied.");
    }

    [Fact]
    public void DisabledProviderFeedbackNamesTheProvider()
    {
        var disabled = new LlmProvider
        {
            Id = "ollama", Name = "Ollama", Kind = LlmProviderKind.Ollama, Enabled = false,
        };
        var service = new RewriteService(new NoEngine(), id => id == disabled.Id ? disabled : null);
        using var listener = new TestEventListener("Deckle-Llm");

        service.Rewrite("euh bonjour", Profile);

        Assert.Contains(
            Feedback(listener),
            f => f.Title == "Rewriter not configured"
              && f.Body == "Provider \"Ollama\" is disabled. Raw transcript copied.");
    }

    [Fact]
    public void ACutReplyComesBackWithItsTextAndOneWarning()
    {
        var service = new RewriteService(
            new SingleEngine("ollama", new ReplyingEngine(Reply(stoppedForLength: true))),
            id => id == Ollama.Id ? Ollama : null);
        using var listener = new TestEventListener("Deckle-Llm");

        GenerationResult result = service.Rewrite("euh bonjour", Profile);

        Assert.Equal("Bonjour, la fin manque", result.Text);
        Assert.True(result.StoppedForLength);
        // The strings live in the Views assembly, which a test does not load:
        // the card is checked by its severity (1 = Warning) and its count.
        Assert.Equal(1, Assert.Single(listener.Events, e => e.EventId == DeckleLlmSource.EvtUserFeedbackEmitted)
            .Payload![0]);
        Assert.Single(listener.Events, e => e.EventId == DeckleLlmSource.EvtRewriteStoppedForLength);
    }

    [Fact]
    public void AWholeReplyEmitsNoFeedback()
    {
        var service = new RewriteService(
            new SingleEngine("ollama", new ReplyingEngine(Reply(stoppedForLength: false))),
            id => id == Ollama.Id ? Ollama : null);
        using var listener = new TestEventListener("Deckle-Llm");

        GenerationResult result = service.Rewrite("euh bonjour", Profile);

        Assert.Equal("Bonjour, la fin manque", result.Text);
        Assert.Empty(Feedback(listener));
        Assert.DoesNotContain(listener.Events, e => e.EventId == DeckleLlmSource.EvtRewriteStoppedForLength);
    }

    static GenerationResult Reply(bool stoppedForLength) =>
        new("Bonjour, la fin manque", 1, 0, 0, 1, 1, 1, StoppedForLength: stoppedForLength);

    private sealed class ReplyingEngine(GenerationResult reply) : IGenerationEngine
    {
        public GenerationResult Generate(GenerationRequest request, CancellationToken cancellationToken) => reply;
    }

    static IEnumerable<(string? Title, string? Body)> Feedback(TestEventListener listener) =>
        listener.Events
            .Where(e => e.EventId == DeckleLlmSource.EvtUserFeedbackEmitted)
            .Select(e => (Field(e, "title"), Field(e, "body")));

    static string? Field(EventWrittenEventArgs e, string name) =>
        e.Payload![e.PayloadNames!.IndexOf(name)] as string;

    private sealed class SingleEngine(string providerId, IGenerationEngine engine) : IGenerationEngineResolver
    {
        public IGenerationEngine? Resolve(string id) => id == providerId ? engine : null;
    }

    private sealed class NoEngine : IGenerationEngineResolver
    {
        public IGenerationEngine? Resolve(string id) => null;
    }

    private sealed class ThrowingEngine(Exception exception) : IGenerationEngine
    {
        public GenerationResult Generate(GenerationRequest request, CancellationToken cancellationToken) =>
            throw exception;
    }
}
