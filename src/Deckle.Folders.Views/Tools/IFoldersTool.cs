using Microsoft.UI.Xaml;
using Deckle.FolderMap;

namespace Deckle.Folders.Views;

public interface IFoldersTool
{
    string Id { get; }

    string Name { get; }

    string Glyph { get; }

    IFoldersToolView CreateView(IFoldersToolHost host);
}

public interface IFoldersToolView
{
    FrameworkElement Content { get; }

    Task ShowAsync(FolderPlace place, string? selection, CancellationToken cancellation);

    void Left() { }

    void ViewOptionsChanged(FolderViewOptions options) { }

    void DisplayChosen(FileListDisplay display) { }
}

public interface IFoldersToolHost
{
    void Open(FolderPlace place);

    void Select(string? path, UIElement? details);

    void RememberMap(MapInventory map);

    MapInventory? RememberedMap(string folder);

    IFileIconProvider Icons { get; }

    void SetRefreshLabel(string? label, string? detail = null);

    FolderViewOptions ViewOptions { get; }

    bool ReadingShownBefore => false;

    FileListDisplay Display { get; }

    void SetDisplayShown(FileListDisplay display);

    void LockView(string? tooltip) { }

    bool DisplayChosenByPerson => true;

    void SetFilterState(IReadOnlyList<MapFileFamily> familiesPresent, int hidden,
        IReadOnlyDictionary<string, IReadOnlyList<string>>? labelsPresent = null);

    void SetBarCommands(UIElement? commands);

    void SetMarksInView(string? folder, int deletes, Func<IReadOnlyList<PhotoFile>>? files);

    bool ApplyingMarks { get; }
}
