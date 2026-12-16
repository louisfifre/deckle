using Xunit;

namespace Deckle.Input.Tests;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class InputObservabilityCollection
{
    public const string Name = "InputObservability";
}
