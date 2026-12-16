using Xunit;

namespace Deckle.Shell.Tests;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class ShellObservabilityCollection
{
    public const string Name = "ShellObservability";
}
