using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace Deckle.Browser.Views;

/// <summary>A row of the history flyout: a day's heading or a page visited. A page row shows its title (the domain
/// when the page had none), the domain alone, and the site's icon when the favicon cache holds one. The icon is read
/// when the list realizes the row, so a long history costs nothing until it is scrolled to. Memory only, never logged.</summary>
public sealed class HistoryLine
{
    private readonly string? _iconPath;
    private ImageSource? _icon;
    private bool _iconRead;

    private HistoryLine(string title, string domain, string url, string? iconPath, bool isHeader)
    {
        Title = title;
        Domain = domain;
        Url = url;
        IsHeader = isHeader;
        _iconPath = iconPath;
    }

    public static HistoryLine Header(string text) => new(text, "", "", null, true);

    public static HistoryLine Page(HistoryEntry entry, string domain, string? iconPath) =>
        new(entry.Title.Length > 0 ? entry.Title : domain, domain, entry.Url, iconPath, false);

    public bool IsHeader { get; }
    public string Title { get; }
    public string Domain { get; }
    public string Url { get; }

    public Visibility HeaderVisibility => IsHeader ? Visibility.Visible : Visibility.Collapsed;
    public Visibility PageVisibility => IsHeader ? Visibility.Collapsed : Visibility.Visible;
    public Visibility GlyphVisibility => Icon is null ? Visibility.Visible : Visibility.Collapsed;

    public ImageSource? Icon
    {
        get
        {
            if (_iconRead || _iconPath is null) return _icon;
            _iconRead = true;
            if (File.Exists(_iconPath)) _icon = new BitmapImage(new Uri(_iconPath)) { DecodePixelWidth = 16 };
            return _icon;
        }
    }
}
