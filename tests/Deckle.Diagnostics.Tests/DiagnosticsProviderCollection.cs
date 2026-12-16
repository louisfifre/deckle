using Xunit;

namespace Deckle.Diagnostics.Tests;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class DiagnosticsProviderCollection
{
    public const string Name = "diagnostics provider singleton";
}
