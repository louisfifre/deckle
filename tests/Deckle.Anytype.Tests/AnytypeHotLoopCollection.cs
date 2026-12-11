using Xunit;

namespace Deckle.Anytype.Tests;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class AnytypeHotLoopCollection
{
    public const string Name = "anytype hot loop counts";
}
