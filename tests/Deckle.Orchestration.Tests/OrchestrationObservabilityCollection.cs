using Xunit;

namespace Deckle.Orchestration.Tests;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class OrchestrationObservabilityCollection
{
    public const string Name = "OrchestrationObservability";
}
