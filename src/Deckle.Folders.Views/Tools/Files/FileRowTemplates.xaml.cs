using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Folders.Views;

// What the rows of the list and of the large rows ask of the tool that shows
// them (FileRowTemplates.xaml): the properties the list shows as columns, and
// the menu of a row, from the button of three dots at its end. The file tool
// and Media are owners.
internal interface IFileRowOwner
{
    IReadOnlyList<ListColumn> ColumnsNow { get; }

    void ShowRowMenu(FrameworkElement anchor, FileRow row);
}

// The one template of a row of the list and the one of a row of the large rows,
// for every tool that shows files as rows (spec, "Moving among folders" 5 and
// 7). The code-behind is there because the templates bind with x:Bind and
// answer the button of three dots.
internal sealed partial class FileRowTemplates : ResourceDictionary
{
    public FileRowTemplates()
    {
        InitializeComponent();
    }

    // The style of the headings and of the large rows' line, for the code that
    // builds the headings.
    private static Style? _cellTextStyle;

    public static Style CellTextStyle => _cellTextStyle ??= (Style)new FileRowTemplates()["ListCellTextStyle"];

    // The tool above the row, found from the button, handles its menu.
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
