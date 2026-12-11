namespace Deckle.Projects;

public sealed class ProjectsHooks
{
    public Func<string, Task>? OpenInFolders { get; init; }
}
