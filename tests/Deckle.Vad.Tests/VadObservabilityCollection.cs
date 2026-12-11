using Xunit;

namespace Deckle.Vad.Tests;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class VadObservabilityCollection
{
    public const string Name = "Vad observability";
}
