using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace Deckle.Movies.Views;

// The home page (every added folder) and the page of one added folder: the
// same page, given a FilmListRequest. It lists through the window's library
// off the UI thread and draws what comes back. A page left before its listing
// ends cancels it and draws nothing.
public sealed partial class FilmListPage : Page
{
    private FilmListRequest _request = null!;

    // Not disposed: the listing's task may still be registering on its token,
    // and a source with no timer and no link holds nothing to release.
    private CancellationTokenSource? _listing;
    private Task _listed = Task.CompletedTask;
    private IReadOnlyList<FilmRow> _rows = [];

    public FilmListPage()
    {
        InitializeComponent();
        // Kept while a film's sheet shows, so Back finds the list as it was
        // left. It lists again on every arrival (OnNavigatedTo), so a change
        // of the folders made meanwhile is not missed.
        NavigationCacheMode = Microsoft.UI.Xaml.Navigation.NavigationCacheMode.Enabled;
    }

    // A film was chosen, by click, Enter or Space.
    public event Action<FilmEntry>? FilmInvoked;

    // The person asked to add a folder from the empty state.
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

    // The folders changed under All films: it lists again. A folder's page
    // lists the one folder, which a change of the others does not touch.
    private void OnStoreChanged()
    {
        if (_request.Folder is null) _listed = ListAsync();
    }

    // F5 lists again, whatever the last listing gave.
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
