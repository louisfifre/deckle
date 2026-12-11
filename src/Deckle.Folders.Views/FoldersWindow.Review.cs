using Microsoft.UI.Xaml;

namespace Deckle.Folders.Views;

public sealed partial class FoldersWindow
{
    public Exception? LastToolFailure { get; private set; }

    public bool HasAddedFolders => _folders.Folders.Count > 0;

    public string? CurrentFolderNameForReview => Place is null ? null : System.IO.Path.GetFileName(Place.Path);

    public IReadOnlyList<string> ToolIds => [.. _tools.Select(t => t.Id)];

    public async Task AddFolderForReviewAsync(string path)
    {
        LastToolFailure = null;
        await AddAndOpen(path);
        ThrowIfToolFailed("files");
    }

    public async Task<bool> DropForReviewAsync(params string[] paths)
    {
        await AddDroppedAsync([.. paths.Where(Directory.Exists)], paths.Length);
        return DropFoldersOnly.Visibility == Visibility.Visible;
    }

    public async Task ShowToolForReviewAsync(string toolId)
    {
        LastToolFailure = null;
        SwitchToWithoutShowing(_tools.First(t => t.Id == toolId));
        await ShowCurrentToolAsync();
        ThrowIfToolFailed(toolId);
    }

    public async Task SelectForReviewAsync(string name)
    {
        if (Place is null) return;
        _selection = System.IO.Path.Combine(Place.Path, name);
        await ShowCurrentToolAsync();
    }

    public async Task ClearSelectionForReviewAsync()
    {
        if (Place is null) return;
        _selection = null;
        await ShowCurrentToolAsync();
    }

    internal IReadOnlyList<string> DetailsSectionTitlesForReview() => DetailsSheet.SectionTitles(DetailsHost.Content as UIElement);

    public void SetDetailsOnForReview(bool on)
    {
        DetailsToggle.IsChecked = on;
        OnDetailsToggleClick(DetailsToggle, new RoutedEventArgs());
    }

    public async Task OpenForReviewAsync(string name)
    {
        if (Place is null) return;
        await NavigateTo(Place.Enter(System.IO.Path.Combine(Place.Path, name)));
    }

    public void SetPaneOpenForReview(bool open) => _pane.SetOpen(open);

    public void EditAddressForReview() => Address.EditAddress();

    public async Task OpenPathForReviewAsync(string path)
    {
        AddressResolution resolution = AddressResolver.Resolve(path, _folders);
        if (resolution.Place is not { } place) throw new InvalidOperationException($"No added folder holds {path}.");
        await NavigateTo(place);
    }

    public bool AddressShowsFullPathForReview => Address.IsFull;

    public bool OpenAddressFullForReview()
    {
        Address.OpenFull();
        return Address.IsFull;
    }

    public bool OpenAddressChevronForReview(int segmentIndex) => Address.OpenChevronListForReview(segmentIndex);

    private void SwitchToWithoutShowing(IFoldersTool tool)
    {
        if (Place is not { } place) return;
        StoreTool(place, tool);
        MarkActiveTool();
    }

    private void ThrowIfToolFailed(string toolId)
    {
        if (LastToolFailure is { } failure)
            throw new InvalidOperationException($"The {toolId} tool failed to show the folder.", failure);
    }
}
