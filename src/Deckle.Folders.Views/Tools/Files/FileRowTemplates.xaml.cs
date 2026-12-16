using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Folders.Views;

internal interface IFileRowOwner
{
    IReadOnlyList<ListColumn> ColumnsNow { get; }

    void ShowRowMenu(FrameworkElement anchor, FileRow row);
}

internal sealed partial class FileRowTemplates : ResourceDictionary
{
    public FileRowTemplates()
    {
        InitializeComponent();
    }

    private static Style? _cellTextStyle;

    public static Style CellTextStyle => _cellTextStyle ??= (Style)new FileRowTemplates()["ListCellTextStyle"];

    private void OnRowMenuClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: FileRow row } anchor) return;
        for (DependencyObject? d = anchor; d is not null; d = VisualTreeHelper.GetParent(d))
        {
            if (d is IFileRowOwner owner)
            {
                owner.ShowRowMenu(anchor, row);
                return;
            }
        }
    }
}
