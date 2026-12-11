using Xunit;

namespace Deckle.Shell.Taskbar.Tests;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class TaskbarObservabilityCollection
{
    public const string Name = "Taskbar observability";
}
