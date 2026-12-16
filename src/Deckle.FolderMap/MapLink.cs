namespace Deckle.FolderMap;

public enum MapLinkForm
{
    MarkdownLink,

    Import,

    Mention,
}

public sealed record MapLinkEvidence(MapLinkForm Form, string RelativePath, int Line);

public sealed record MapLink(string FromId, string ToId, IReadOnlyList<MapLinkEvidence> Evidence);
