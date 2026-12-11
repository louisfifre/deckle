using Xunit;

namespace Deckle.Lighting.Ambient.Tests;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class AmbientObservabilityCollection
{
    public const string Name = "AmbientObservability";
}
