using Deckle.Core;

namespace Deckle.Folders;

public enum AddressFailure
{
    None,
    Empty,
    NotFound,
    OutsideAddedFolders,
}

public sealed record AddressResolution(FolderPlace? Place, AddressFailure Failure);

public static class AddressResolver
{
    public const int MaxSuggestions = 8;

    public static AddressResolution Resolve(string text, AddedFolderStore folders)
    {
        string trimmed = text.Trim().Trim('"');
        if (trimmed.Length == 0) return new(null, AddressFailure.Empty);

        string path;
        try { path = FolderPaths.Normalize(Environment.ExpandEnvironmentVariables(trimmed)); }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return new(null, AddressFailure.NotFound);
        }

        AddedFolder? root = folders.Owning(path);
        if (root is null) return new(null, AddressFailure.OutsideAddedFolders);
        if (!Directory.Exists(path)) return new(null, AddressFailure.NotFound);
        return new(new FolderPlace(root, path), AddressFailure.None);
    }

    public static IReadOnlyList<string> Suggestions(string text, AddedFolderStore folders)
    {
        string typed = text.Trim().Trim('"');
        if (typed.Length == 0) return [];

        var rootsAhead = folders.Folders
            .Where(f => f.Path.StartsWith(typed, StringComparison.OrdinalIgnoreCase)
                        && !FolderPaths.Comparer.Equals(f.Path, typed.TrimEnd('\\')))
            .Select(f => f.Path);

        string? parent;
        string prefix;
        if (typed.EndsWith('\\'))
        {
            parent = typed;
            prefix = "";
        }
        else
        {
            try { parent = System.IO.Path.GetDirectoryName(typed); }
            catch (ArgumentException) { return [.. rootsAhead.Take(MaxSuggestions)]; }
            prefix = System.IO.Path.GetFileName(typed);
        }

        IEnumerable<string> below = [];
        if (!string.IsNullOrEmpty(parent) && folders.Owning(parent) is not null)
        {
            below = FolderListing.Subfolders(parent)
                .Where(e => e.Name.StartsWith(prefix, StringComparison.CurrentCultureIgnoreCase))
                .Select(e => e.Path);
        }

        return [.. rootsAhead.Concat(below).Distinct(FolderPaths.Comparer).Take(MaxSuggestions)];
    }
}
