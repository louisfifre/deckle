using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Projects.Views;

internal sealed partial class CategoryPage
{
    private readonly HashSet<string> _drawn = [];

    private bool _building;

    private IReadOnlyList<ProjectEntry> Build()
    {
        if (_context.Store.FindCategory(_categoryId) is not { } category) return [];

        if (!TitleEditor.IsEditing) TitleEditor.Text = category.Name;

        IReadOnlyList<ProjectEntry> projects = ProjectsHere();
        CountText.Text = projects.Count switch
        {
            0 => ProjectsText.Get("Category_CountNone"),
            1 => ProjectsText.Get("Category_CountOne"),
            _ => ProjectsText.Format("Category_Count_Format", projects.Count),
        };

        EmptyText.Visibility = projects.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        List<ProjectEntry> fresh = [.. projects.Where(p => !_drawn.Contains(p.Id))];
        _drawn.Clear();
        foreach (ProjectEntry project in projects) _drawn.Add(project.Id);

        _building = true;
        try
        {
            Rows.Items.Clear();
            foreach (ProjectEntry project in projects) Rows.Items.Add(new CategoryRow(_context, project));
        }
        finally
        {
            _building = false;
        }
        return fresh;
    }

    private IEnumerable<CategoryRow> RowControls() => Rows.Items.OfType<CategoryRow>();

    private CategoryRow? RowOf(string projectId) => RowControls().FirstOrDefault(r => r.ProjectId == projectId);

    private void RefreshAllRows()
    {
        foreach (CategoryRow row in RowControls()) row.Refresh();
    }

    private void OnRowClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is CategoryRow row) _context.Navigate(new ProjectsTarget.Project(row.ProjectId));
    }
}
