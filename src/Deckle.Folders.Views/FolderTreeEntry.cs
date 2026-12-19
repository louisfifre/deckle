using System.ComponentModel;

namespace Deckle.Folders.Views;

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
