using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace Deckle.Movies.Views;

// The sheet of one film: everything its file declares, read-only. A value the
// file wrote none for, and the format fills in, carries a tag that says so in
// words and is read so by a screen reader: colour never tells it alone. The
// page is given the FilmEntry as its navigation parameter and draws the
// FilmSheet built from it.
public sealed partial class FilmSheetPage : Page
{
    // The width of the label column of a Windows Settings specification card.
    private const double LabelWidth = 220;

    private FilmSheet? _sheet;

    public FilmSheetPage()
    {
        InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _sheet = FilmSheet.For((FilmEntry)e.Parameter);
        Draw(_sheet);
    }

    internal string ShownHeading => HeadingText.Text;

    internal bool IsFailureShown => FailureBar.IsOpen;

    // The rows as drawn, flattened for the window's review surface.
    internal IReadOnlyList<(string Section, string Label, string Value, bool FormatDefault)> ShownRows =>
        _sheet is null
            ? []
            : [.. _sheet.Sections.SelectMany(s => s.Rows.Select(r =>
                (s.Title, r.Label, r.Value, r.Source == SheetValueSource.FormatDefault)))];

    private void Draw(FilmSheet sheet)
    {
        HeadingText.Text = sheet.Heading;
        SubheadingText.Text = sheet.Subheading ?? "";
        SubheadingText.Visibility = sheet.Subheading is null ? Visibility.Collapsed : Visibility.Visible;

        if (sheet.Failure is { } failure)
        {
            FailureBar.Message = FilmFailureText.Of(failure.Kind);
            FailureBar.IsOpen = true;
        }
        else FailureBar.IsOpen = false;

        SectionsPanel.Children.Clear();
        foreach (SheetSection section in sheet.Sections)
        {
            SectionsPanel.Children.Add(Header(section.Title));
            SectionsPanel.Children.Add(Card(section));
        }
    }

    // The margin of a Windows Settings section header.
    private static TextBlock Header(string title) => new()
    {
        Text = title,
        Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"],
        Margin = new Thickness(1, 30, 0, 6),
    };

    private static Border Card(SheetSection section)
    {
        var rows = new StackPanel { Spacing = 12 };
        foreach (SheetRow row in section.Rows) rows.Children.Add(RowOf(row));

        return new Border
        {
            Background = Brush("CardBackgroundFillColorDefaultBrush"),
            BorderBrush = Brush("CardStrokeColorDefaultBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = (CornerRadius)Application.Current.Resources["ControlCornerRadius"],
            Padding = new Thickness(16, 12, 16, 12),
            Child = rows,
        };
    }

    private static Grid RowOf(SheetRow row)
    {
        var grid = new Grid { ColumnSpacing = 16 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(LabelWidth) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var label = new TextBlock
        {
            Text = row.Label,
            Foreground = Brush("TextFillColorSecondaryBrush"),
            TextWrapping = TextWrapping.Wrap,
        };
        var value = new TextBlock { Text = row.Value, IsTextSelectionEnabled = true, TextWrapping = TextWrapping.Wrap };
        Grid.SetColumn(value, 1);
        grid.Children.Add(label);

        if (row.Source == SheetValueSource.FormatDefault)
        {
            // The value, then on the same line the tag that says the file wrote none.
            var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            line.Children.Add(value);
            line.Children.Add(FormatDefaultTag());
            Grid.SetColumn(line, 1);
            grid.Children.Add(line);
            AutomationProperties.SetName(grid, MoviesText.Format("Sheet_RowFormatDefault_Format", row.Label, row.Value));
        }
        else
        {
            grid.Children.Add(value);
        }
        return grid;
    }

    private static Border FormatDefaultTag() => new()
    {
        Background = Brush("SubtleFillColorSecondaryBrush"),
        CornerRadius = (CornerRadius)Application.Current.Resources["ControlCornerRadius"],
        Padding = new Thickness(6, 0, 6, 0),
        VerticalAlignment = VerticalAlignment.Center,
        Child = new TextBlock
        {
            Text = MoviesText.Get("Sheet_FormatDefault"),
            Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
        },
    };

    private static Microsoft.UI.Xaml.Media.Brush Brush(string key) =>
        (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources[key];
}
