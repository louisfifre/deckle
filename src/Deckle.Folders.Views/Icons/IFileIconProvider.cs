using Microsoft.UI.Xaml.Media;

namespace Deckle.Folders.Views;

public interface IFileIconProvider
{
    Task<ImageSource?> GetAsync(string path, bool isFolder, int pixelSize, CancellationToken cancellation);

    Task<ImageSource?> GetThumbnailAsync(string path, int pixelSize, CancellationToken cancellation);
}
