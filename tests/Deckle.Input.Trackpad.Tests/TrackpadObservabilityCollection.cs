using Xunit;

namespace Deckle.Input.Trackpad.Tests;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class TrackpadObservabilityCollection
{
    public const string Name = "TrackpadObservability";
}
