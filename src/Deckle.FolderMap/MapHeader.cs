namespace Deckle.FolderMap;

// What a file declares of itself at its top (glossary: Header): a name, a
// description, a version, whichever the file gives. Never written by a model.
public sealed record MapHeader(string? Name, string? Description, string? Version);
