using Microsoft.UI.Xaml;
using Deckle.FolderMap;

namespace Deckle.Folders.Views;

internal sealed class SizesFilesHost(IFoldersToolHost window, Action<string?, UIElement?> select) : IFoldersToolHost
{
    public void Open(FolderPlace place) => window.Open(place);

    public void Select(string? path, UIElement? details) => select(path, details);

    public void RememberMap(MapInventory map) => window.RememberMap(map);

    public MapInventory? RememberedMap(string folder) => window.RememberedMap(folder);

    public IFileIconProvider Icons => window.Icons;

    public void SetRefreshLabel(string? label, string? detail = null) => window.SetRefreshLabel(label, detail);

    public FolderViewOptions ViewOptions => window.ViewOptions;

    public FileListDisplay Display => FileListDisplay.List;

    public void SetDisplayShown(FileListDisplay display)
    {
    }

    public void LockView(string? tooltip) => window.LockView(tooltip);

    public bool DisplayChosenByPerson => window.DisplayChosenByPerson;

    public void SetFilterState(IReadOnlyList<MapFileFamily> familiesPresent, int hidden,
        IReadOnlyDictionary<string, IReadOnlyList<string>>? labelsPresent = null) =>
        window.SetFilterState(familiesPresent, hidden, labelsPresent);

    public void SetBarCommands(UIElement? commands) => window.SetBarCommands(commands);

    public void SetMarksInView(string? folder, int deletes, Func<IReadOnlyList<PhotoFile>>? files) =>
        window.SetMarksInView(folder, deletes, files);

    public bool ApplyingMarks => window.ApplyingMarks;
}
