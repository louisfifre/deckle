using Deckle.Core;
using Deckle.FolderMap;

namespace Deckle.Folders;

public sealed record PhotoSection(FolderSection Section, IReadOnlyList<PhotoFile> Photos);

public sealed record PhotoArranged(
    IReadOnlyList<PhotoSection> Sections, int Hidden, IReadOnlyList<MapFileFamily> FamiliesPresent,
    IReadOnlyDictionary<string, IReadOnlyList<string>>? LabelsPresent = null)
{
    public IEnumerable<PhotoFile> Photos => Sections.SelectMany(s => s.Photos);
}

public static class PhotoArrangement
{
    public static PhotoArranged Arrange(
        IEnumerable<PhotoFile> photos, Func<PhotoFile, FileMark> markOf, FolderViewOptions options,
        ItemLabels? labels = null)
    {
        var byPath = new Dictionary<string, PhotoFile>(FolderPaths.Comparer);
        foreach (PhotoFile photo in photos) byPath[photo.Path] = photo;

        FolderArranged arranged = FolderArrangement.Arrange(
            byPath.Values.Select(p => new FolderEntry(p.Name, p.Path, false, p.Size, p.Modified)),
            e => markOf(byPath[e.Path]),
            options,
            labels);

        return new PhotoArranged(
            [.. arranged.Sections.Select(s => new PhotoSection(s, [.. s.Entries.Select(e => byPath[e.Path])]))],
            arranged.Hidden,
            arranged.FamiliesPresent,
            arranged.LabelsPresent);
    }
}
