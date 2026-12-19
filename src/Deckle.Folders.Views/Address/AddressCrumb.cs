using Microsoft.UI.Xaml;

namespace Deckle.Folders.Views;

internal sealed class AddressCrumb
{
    public AddressCrumb(PathSegment segment, FolderPlace place, bool hasSubfolders)
    {
        Name = segment.Name;
        Place = place;
        ChevronVisibility = hasSubfolders ? Visibility.Visible : Visibility.Collapsed;
        ChevronLabel = FoldersText.Format("Address_Chevron_Format", segment.Name);
    }

    public string Name { get; }
    public FolderPlace Place { get; }
    public Visibility ChevronVisibility { get; }
    public string ChevronLabel { get; }

    public override string ToString() => Name;
}
