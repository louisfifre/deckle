using Microsoft.UI.Xaml;

namespace Deckle.Projects.Views;

internal sealed partial class HomePage : IProjectCardCommands
{
    private void OnNewCategoryClick(object sender, RoutedEventArgs e) => NewCategory();

    private void OnAddProjectClick(object sender, RoutedEventArgs e) => _ = AddProjectAsync();

    private ProjectCategory NewCategory()
    {
        ProjectCategory category = _context.Store.CreateCategory();
        _renameCategoryId = category.Id;
        return category;
    }

    private Task AddProjectAsync() => _context.AddProjectAsync();

    public void Move(string projectId, string? categoryId) => _context.Store.MoveProject(projectId, categoryId);

    public void MoveToNewCategory(string projectId)
    {
        ProjectCategory category = NewCategory();
        _context.Store.MoveProject(projectId, category.Id);
    }

    public void Rename(string projectId) => _context.Navigate(new ProjectsTarget.Project(projectId, BeginRename: true));

    public void Remove(string projectId) => _context.Workspace.RemoveProject(projectId);
}
