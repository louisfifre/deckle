namespace Deckle.Folders;

public sealed record PhotoFile(string Name, string Path, long Size, DateTime Modified)
{
    public bool IsRaw => PhotoFormats.IsRaw(Path);

    public bool IsVideo => PhotoFormats.IsVideo(Path);
}

public sealed record PhotoFolderResult(IReadOnlyList<PhotoFile> Photos, FolderListingFailure Failure)
{
    public bool Succeeded => Failure == FolderListingFailure.None;
}

public static class PhotoFolder
{
    public static PhotoFolderResult List(string folder)
    {
        FolderListingResult listing = FolderListing.List(folder);
        if (!listing.Succeeded) return new PhotoFolderResult([], listing.Failure);

        List<PhotoFile> photos = [.. listing.Entries
            .Where(e => !e.IsFolder && PhotoFormats.IsMedia(e.Name))
            .Select(e => new PhotoFile(e.Name, e.Path, e.Size ?? 0, e.Modified))];
        return new PhotoFolderResult(photos, FolderListingFailure.None);
    }
}
