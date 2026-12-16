using Xunit;

namespace Deckle.Llm.Rewrite.Tests;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class LlmRewriteObservabilityCollection
{
    public const string Name = "LlmRewriteObservability";
}
