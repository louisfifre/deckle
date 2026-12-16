using System.Collections.ObjectModel;

namespace Deckle.Folders.Views;

internal sealed class FileGroup(string header, IEnumerable<FileRow> rows) : ObservableCollection<FileRow>(rows)
{
    public string Title { get; } = header;
}
