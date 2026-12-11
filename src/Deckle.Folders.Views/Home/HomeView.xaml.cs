using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Folders.Views;

internal sealed record HomeSection(string? Header, IReadOnlyList<AddedFolder> Folders)
{
    public Visibility HeaderVisibility => Header is null ? Visibility.Collapsed : Visibility.Visible;
}

internal sealed partial class HomeView : UserControl
{
    public HomeView()
    {
        InitializeComponent();
    }

    public event Action<AddedFolder>? FolderOpened;

    public void Show(FolderGrouping grouping)
    {
        List<HomeSection> sections = [];
        sections.AddRange(grouping.Groups
            .Where(g => g.Folders.Count > 0)
            .Select(g => new HomeSection(g.Group.Name, g.Folders)));
        if (grouping.Ungrouped.Count > 0) sections.Add(new HomeSection(null, grouping.Ungrouped));
        Sections.ItemsSource = sections;
    }

    private void OnTileInvoked(ItemsView sender, ItemsViewItemInvokedEventArgs args)
    {
        if (args.InvokedItem is AddedFolder folder) FolderOpened?.Invoke(folder);
    }
}
