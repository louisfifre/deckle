using Xunit;

namespace Deckle.Anytype.Tests;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class AnytypeUserIncidentCollection
{
    public const string Name = "anytype user incident";
}
