using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace Deckle.Movies.Views;

public sealed partial class FilmListPage : Page
{
    private FilmListRequest _request = null!;

    private CancellationTokenSource? _listing;
    private Task _listed = Task.CompletedTask;
    private IReadOnlyList<FilmRow> _rows = [];

    public FilmListPage()
    {
        InitializeComponent();
        NavigationCacheMode = Microsoft.UI.Xaml.Navigation.NavigationCacheMode.Enabled;
    }

    public event Action<FilmEntry>? FilmInvoked;

    public event Action? AddFolderRequested;

    internal FilmListRequest Request => _request;

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _request = (FilmListRequest)e.Parameter;
        HeadingText.Text = _request.Heading;
        _request.Store.Changed += OnStoreChanged;
        _listed = ListAsync();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        _request.Store.Changed -= OnStoreChanged;
        _listing?.Cancel();
    }

    private void OnStoreChanged()
    {
        if (_request.Folder is null) _listed = ListAsync();
    }

    private void OnRefreshAccelerator(Microsoft.UI.Xaml.Input.KeyboardAccelerator sender,
        Microsoft.UI.Xaml.Input.KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        _listed = ListAsync();
    }

    private void OnFilmClick(object sender, ItemClickEventArgs e) => Open((FilmRow)e.ClickedItem);

    private void Open(FilmRow row) => FilmInvoked?.Invoke(row.Film);

    private void OnAddFolderClick(object sender, RoutedEventArgs e) => AddFolderRequested?.Invoke();
}
