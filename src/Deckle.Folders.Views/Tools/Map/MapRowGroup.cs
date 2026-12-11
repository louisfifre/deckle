using Deckle.FolderMap;

namespace Deckle.Folders.Views;

internal sealed class MapRowGroup : List<MapRow>
{
    public MapRowGroup(MapSection section, IEnumerable<MapRow> rows) : base(rows)
    {
        Title = MapKindText.Plural(section.Kind);
        CountText = MapKindText.Count(section.Count);
    }

    public MapRowGroup(string title, IEnumerable<MapRow> rows) : base(rows)
    {
        Title = title;
        CountText = MapKindText.Count(Count);
    }

    public string Title { get; }
    public string CountText { get; }
}
