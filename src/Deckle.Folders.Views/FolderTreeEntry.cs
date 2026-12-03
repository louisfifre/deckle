using System.ComponentModel;

namespace Deckle.Folders.Views;

// What a node of the folder tree shows: a folder's name and where it is. The
// reason is the tooltip of a folder that could not be read; it is set once
// the node has tried to load its children, after the node is on screen.
internal sealed class FolderTreeEntry(string name, string path) : INotifyPropertyChanged
{
    private string? _reason;

    public string Name { get; } = name;

    public string Path { get; } = path;

    public string? Reason
    {
        get => _reason;
        set
        {
            if (_reason == value) return;
            _reason = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Reason)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}
