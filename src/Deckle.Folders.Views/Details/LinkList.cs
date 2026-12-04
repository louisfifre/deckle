using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Deckle.Core;

namespace Deckle.Folders.Views;

// One file of a Links list: its name, where it is (the tooltip), and whether
// the link goes both ways.
// A line may carry its type in words (Map's lists: "Cites · import"), which then
// stands beside the name in place of "both ways".
internal readonly record struct LinkLine(string Name, string Place, bool Mutual, string? Type = null);

// "Cites (4)" then one line per file, by name; a link both ways says so after
// the name, in secondary text (12.8a). Plain text (Open 23). Added to the
// section only when it holds at least one file: the panels of Map and of every
// other mode draw their Links lists alike.
internal static class LinkList
{
    public static void Add(Panel section, string titleKey, IEnumerable<LinkLine> links)
    {
        List<LinkLine> ordered = [.. links
            .OrderBy(l => l.Name, FolderNameOrder.Comparer)
            .ThenBy(l => l.Place, StringComparer.Ordinal)];
        if (ordered.Count == 0) return;

        var list = new StackPanel { Spacing = 4 };
        list.Children.Add(new TextBlock
        {
            Text = FoldersText.Format(titleKey, ordered.Count),
            Style = Resource<Style>("CaptionTextBlockStyle"),
            FontWeight = FontWeights.SemiBold,
        });
        foreach (LinkLine link in ordered)
        {
            var line = new TextBlock
            {
                Style = Resource<Style>("CaptionTextBlockStyle"),
                TextTrimming = TextTrimming.CharacterEllipsis,
                TextWrapping = TextWrapping.NoWrap,
            };
            line.Inlines.Add(new Run { Text = link.Name });
            if (link.Type is not null)
                line.Inlines.Add(new Run
                {
                    Text = " · " + link.Type,
                    Foreground = Resource<Brush>("TextFillColorSecondaryBrush"),
                });
            else if (link.Mutual)
                line.Inlines.Add(new Run
                {
                    Text = " · " + FoldersText.Get("Map_Mutual"),
                    Foreground = Resource<Brush>("TextFillColorSecondaryBrush"),
                });
            ToolTipService.SetToolTip(line, link.Place);
            list.Children.Add(line);
        }
        section.Children.Add(list);
    }

    private static T Resource<T>(string key) => (T)Application.Current.Resources[key];
}
