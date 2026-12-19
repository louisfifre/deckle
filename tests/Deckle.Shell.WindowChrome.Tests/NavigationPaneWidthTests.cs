using Deckle.Shell.WindowChrome;
using Xunit;
using Row = Deckle.Shell.WindowChrome.NavigationPaneWidth.Row;

namespace Deckle.Shell.WindowChrome.Tests;

[Trait("Category", "unit")]
public class NavigationPaneWidthTests
{
    private const double Compact = 48;

    [Fact]
    public void The_pane_is_as_wide_as_its_longest_label()
    {
        double width = NavigationPaneWidth.Of(
            [new Row(0, HasIcon: true, HasChildren: false, LabelWidth: 60),
             new Row(0, HasIcon: true, HasChildren: false, LabelWidth: 110)],
            Compact);

        Assert.Equal(48 + 26 + 110, width);
    }

    [Fact]
    public void A_nested_label_counts_with_its_indentation()
    {
        double width = NavigationPaneWidth.Of(
            [new Row(0, HasIcon: true, HasChildren: true, LabelWidth: 50),
             new Row(1, HasIcon: false, HasChildren: false, LabelWidth: 100)],
            Compact);

        Assert.Equal(8 + 31 + 8 + 26 + 100, width);
    }

    [Fact]
    public void A_node_makes_room_for_its_chevron()
    {
        double width = NavigationPaneWidth.Of(
            [new Row(0, HasIcon: true, HasChildren: true, LabelWidth: 100)], Compact);

        Assert.Equal(48 + 26 + 100 + 26, width);
    }

    [Fact]
    public void A_label_longer_than_the_default_pane_trims_rather_than_widens_it()
    {
        double width = NavigationPaneWidth.Of(
            [new Row(0, HasIcon: true, HasChildren: false, LabelWidth: 900)], Compact);

        Assert.Equal(NavigationPaneWidth.Widest, width);
    }

    [Fact]
    public void A_pane_without_labels_keeps_the_compact_width()
    {
        Assert.Equal(Compact, NavigationPaneWidth.Of([], Compact));
    }
}
