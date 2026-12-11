using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace Deckle.Browser.Views;

public sealed class BookmarkLine : INotifyPropertyChanged
{
    private readonly string? _iconPath;
    private ImageSource? _icon;
    private bool _iconRead;
    private string _title;
    private bool _isEditing;

    public BookmarkLine(Bookmark bookmark, string domain, string? iconPath)
    {
        Url = bookmark.Url;
        Domain = domain;
        _title = bookmark.Title.Length > 0 ? bookmark.Title : domain;
        _iconPath = iconPath;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Url { get; }
    public string Domain { get; }

    public string Title
    {
        get => _title;
        set
        {
            if (_title == value) return;
            _title = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Title)));
        }
    }

    public bool IsEditing
    {
        get => _isEditing;
        set
        {
            if (_isEditing == value) return;
            _isEditing = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsEditing)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ViewVisibility)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(EditVisibility)));
        }
    }

    public Visibility ViewVisibility => _isEditing ? Visibility.Collapsed : Visibility.Visible;
    public Visibility EditVisibility => _isEditing ? Visibility.Visible : Visibility.Collapsed;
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
