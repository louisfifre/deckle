namespace Deckle.Projects.Views;

internal sealed partial class HomePage
{
    public bool IsEmptyStateShown => EmptyState.Visibility == Microsoft.UI.Xaml.Visibility.Visible;

    public bool HasFold => _fold is not null;

    public void SetFoldOpenForReview(bool open)
    {
        if (_fold is not null) _fold.IsOpen = open;
    }

    public ProjectCard? CardForReview(string name)
    {
        string? id = _context.Store.Projects.FirstOrDefault(p => p.DisplayName == name)?.Id;
        if (id is null) return null;
        foreach (CategorySection section in _categorySections)
            if (section.Cards.CardOf(id) is { } card) return card;
        return _fold?.Cards.CardOf(id);
    }

    public int FirstGridColumnsForReview => _categorySections.FirstOrDefault()?.Cards.ColumnsForReview ?? 0;

    public bool FirstGridShowsMoreTileForReview => _categorySections.FirstOrDefault()?.Cards.ShowsMoreTile ?? false;
}
