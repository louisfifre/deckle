using Deckle.Core;

namespace Deckle.Projects;

public abstract record ProjectsTarget
{
    private ProjectsTarget() { }

    public ProjectsTarget Place => this is Project { BeginRename: true } project
        ? project with { BeginRename = false }
        : this;

    public bool BeginsRename => this is Project { BeginRename: true };

    public sealed record Home : ProjectsTarget;

    public sealed record Category(string CategoryId) : ProjectsTarget;

    public sealed record Project(string ProjectId, bool BeginRename = false) : ProjectsTarget;

    public static Func<ProjectsTarget, bool> NamesProject(string projectId) =>
        target => target is Project project && project.ProjectId == projectId;

    public static Func<ProjectsTarget, bool> NamesCategory(string categoryId) =>
        target => target is Category category && category.CategoryId == categoryId;
}
