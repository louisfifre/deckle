using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Projects.Views;

internal sealed partial class CategoryPage
{
    public Button DeleteLink => DeleteButton;

    private void OnDeleteFlyoutOpening(object? sender, object e)
    {
        string name = _context.Store.FindCategory(_categoryId)?.Name ?? "";
        int count = ProjectsHere().Count;
        DeleteQuestion.Text = count switch
        {
            0 => ProjectsText.Format("Category_DeleteQuestionNone_Format", name),
            1 => ProjectsText.Format("Category_DeleteQuestionOne_Format", name),
            _ => ProjectsText.Format("Category_DeleteQuestion_Format", name, count),
        };
    }

    private void OnDeleteConfirmed(object sender, RoutedEventArgs e)
    {
        DeleteFlyout.Hide();
        _context.Store.DeleteCategory(_categoryId);
    }
}