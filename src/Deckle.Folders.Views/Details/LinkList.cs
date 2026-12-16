using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Deckle.Core;

namespace Deckle.Folders.Views;

internal readonly record struct LinkLine(string Name, string Place, bool Mutual, string? Type = null);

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
