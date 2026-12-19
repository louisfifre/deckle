using Microsoft.UI.Xaml.Controls;

namespace Deckle.Projects.Views;

public sealed partial class ProjectsWindow
{
    public bool ShowCategoryForReview(string name)
    {
        ProjectCategory? category = _workspace.Store.Categories.FirstOrDefault(c => c.Name == name);
        if (category is null) return false;
        ShowForReview(new ProjectsTarget.Category(category.Id));
        return true;
    }

    public Button? DeleteCategoryButtonForReview => (_page as CategoryPage)?.DeleteLink;
}
