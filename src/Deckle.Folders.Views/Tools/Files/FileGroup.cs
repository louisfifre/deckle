using System.Collections.ObjectModel;
using Microsoft.UI.Xaml.Data;

namespace Deckle.Folders.Views;

// One section of a grouped file list: its items, and the header the list
// draws above them, the section's name and its count.
internal sealed class FileGroup(string header, IEnumerable<FileRow> rows) : ObservableCollection<FileRow>(rows)
{
    public string Header { get; } = header;
}

// The header template's source is the collection view's group, whose Group is
// the FileGroup.
internal sealed class FileGroupHeaderConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language) =>
        (value as FileGroup)?.Header ?? "";

    public object ConvertBack(object value, Type targetType, object parameter, string language) =>
        throw new NotSupportedException();
}
