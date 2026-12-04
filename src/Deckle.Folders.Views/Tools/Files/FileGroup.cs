using System.Collections.ObjectModel;

namespace Deckle.Folders.Views;

// One section of a grouped file list: its items, and the header the list
// draws above them, the section's name and its count.
internal sealed class FileGroup(string header, IEnumerable<FileRow> rows) : ObservableCollection<FileRow>(rows)
{
    // Title, not Header: the header template binds it in pages that hold
    // an element named Header, which an x:Bind path would reach first.
    public string Title { get; } = header;
}
