using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Projects.Views;

internal sealed class CategorySection : UserControl
{
    private readonly TextBlock _hint;
    private readonly Action _openCategory;
    private string _name;

    public CategorySection(
        ProjectsContext context, IProjectCardCommands commands, ProjectCategory category, IReadOnlyList<ProjectEntry> projects)
    {
        CategoryId = category.Id;
        _name = category.Name;

        _openCategory = () => context.Navigate(new ProjectsTarget.Category(category.Id));

        Header = new CategoryHeader(category, projects.Count, _openCategory);
        Header.Renamed += name => context.Store.RenameCategory(category.Id, name);

        Cards = new ProjectGrid(context, commands);

        _hint = Themed.Text("TextFillColorSecondaryBrush", "CaptionTextBlockStyle");
        _hint.Text = ProjectsText.Get("Home_CategoryEmpty");

        var panel = new StackPanel
        {
            Spacing = 12,
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            Children = { Header, _hint, Cards },
        };

        FrameworkElement dropTarget = CategoryDropTarget.Attach(panel, () => _name, projectId => context.Store.Find(projectId)?.CategoryId == category.Id, projectId =>
        {
            if (context.Store.Find(projectId)?.CategoryId != category.Id) commands.Move(projectId, category.Id);
        });

        Content = dropTarget;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;

        Update(category, projects);
    }

    public string CategoryId { get; }

    public CategoryHeader Header { get; }

    public ProjectGrid Cards { get; }

    public void Update(ProjectCategory category, IReadOnlyList<ProjectEntry> projects)
    {
        _name = category.Name;
        Header.Update(category.Name, projects.Count);
        Cards.SetProjects(projects, category.Name, _openCategory);
        _hint.Visibility = projects.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        Cards.Visibility = projects.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
    }
}
