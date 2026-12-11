using System.ComponentModel;
using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Browser.Views;

public sealed class PanelItem(BrowserItem item) : INotifyPropertyChanged
{
    private ImageSource? _icon;
    private bool _isSelected;
    private bool _isHovered;
    private bool _isBeside;
    private bool _canShowBeside;
    private bool _inSplit;
    private bool _isPlaying;
    private bool _inRail;
    private string _title = "";

    public BrowserItem Item { get; } = item;

    public WebView2? View { get; set; }

    public bool Started { get; set; }

    public bool PictureInPictureEntered { get; set; }

    public ReaderState Reader { get; set; }

    public PageNotice Notice { get; set; }

    public Uri? UpgradedFrom { get; set; }

    public string PageUrl { get; set; } = "";

    public int BlockedCount { get; set; }

    public string? CosmeticScriptId { get; set; }
    public int CosmeticTicket { get; set; }
    public string? CosmeticScript { get; set; }

    public Deckle.Browser.Adblock.CosmeticResources? CosmeticResources { get; set; }

    public string? NavigationWorkId { get; set; }
    public long NavigationStartedAt { get; set; }

    public int Generation { get; set; }

    public TaskCompletionSource Loaded { get; set; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public TaskCompletionSource<bool>? Navigation { get; set; }

    public string Title
    {
        get => _title;
        set
        {
            if (Set(ref _title, value)) Raise(nameof(Tooltip));
        }
    }

    public string Tooltip => _title.Length > 0 ? _title : BrowserText.Get("Tab_Untitled");

    public override string ToString() => Tooltip;

    public ImageSource? Icon
    {
        get => _icon;
        set
        {
            if (!Set(ref _icon, value)) return;
            Raise(nameof(IconVisibility));
            Raise(nameof(GlyphVisibility));
        }
    }

    public Visibility IconVisibility => _icon is null ? Visibility.Collapsed : Visibility.Visible;
    public Visibility GlyphVisibility => _icon is null ? Visibility.Visible : Visibility.Collapsed;

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (!Set(ref _isSelected, value)) return;
            Raise(nameof(SelectedVisibility));
            Raise(nameof(CloseVisibility));
        }
    }

    public Visibility SelectedVisibility => _isSelected ? Visibility.Visible : Visibility.Collapsed;

    public bool IsBeside
    {
        get => _isBeside;
        set
        {
            if (Set(ref _isBeside, value)) Raise(nameof(BesideVisibility));
        }
    }

    public Visibility BesideVisibility => _isBeside ? Visibility.Visible : Visibility.Collapsed;

    public bool CanShowBeside
    {
        get => _canShowBeside;
        set
        {
            if (Set(ref _canShowBeside, value)) Raise(nameof(ShowBesideVisibility));
        }
    }

    public Visibility ShowBesideVisibility => _canShowBeside ? Visibility.Visible : Visibility.Collapsed;

    public bool InSplit
    {
        get => _inSplit;
        set
        {
            if (Set(ref _inSplit, value)) Raise(nameof(CloseSplitVisibility));
        }
    }

    public Visibility CloseSplitVisibility => _inSplit ? Visibility.Visible : Visibility.Collapsed;

    public bool IsHovered
    {
        get => _isHovered;
        set
        {
            if (!Set(ref _isHovered, value)) return;
            Raise(nameof(CloseVisibility));
        }
    }

    public bool InRail
    {
        get => _inRail;
        set
        {
            if (!Set(ref _inRail, value)) return;
            Raise(nameof(TitleVisibility));
            Raise(nameof(CloseVisibility));
        }
    }

    public Visibility TitleVisibility => _inRail ? Visibility.Collapsed : Visibility.Visible;

    public Visibility CloseVisibility => !_inRail && (_isHovered || _isSelected) ? Visibility.Visible : Visibility.Collapsed;

    public bool IsPlaying
    {
        get => _isPlaying;
        set
        {
            if (Set(ref _isPlaying, value)) Raise(nameof(PlayingVisibility));
        }
    }

    public Visibility PlayingVisibility => _isPlaying ? Visibility.Visible : Visibility.Collapsed;

    public event PropertyChangedEventHandler? PropertyChanged;

    private bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        Raise(name!);
        return true;
    }

    private void Raise(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public enum PageNotice
{
    None,
    NoSecureConnection,
    Crashed,
}
