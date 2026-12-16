namespace Deckle.Paste;

public sealed record PasteSaveResult(bool Succeeded, IReadOnlyList<string> SavedPaths, string? Error)
{
    internal static PasteSaveResult Saved(IReadOnlyList<string> paths) => new(true, paths, null);

    internal static PasteSaveResult Failed(string error, IReadOnlyList<string>? savedSoFar = null) =>
        new(false, savedSoFar ?? [], error);
}
