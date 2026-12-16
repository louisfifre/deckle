using System.Text.RegularExpressions;

namespace Deckle.Folders;

public static partial class PhotoSidecars
{
    public static IReadOnlyList<string> Of(string photoPath)
    {
        string? folder = Path.GetDirectoryName(photoPath);
        if (folder is null || !Directory.Exists(folder)) return [];
        string name = Path.GetFileName(photoPath);
        string stem = Path.GetFileNameWithoutExtension(photoPath);
        string ext = Path.GetExtension(photoPath);

        var found = new List<string>();
        try
        {
            foreach (string candidate in Directory.EnumerateFiles(folder, stem + "*" + ext + ".xmp"))
            {
                string candidateName = Path.GetFileName(candidate);
                if (candidateName.Equals(name + ".xmp", StringComparison.OrdinalIgnoreCase)
                    || IsDuplicateOf(candidateName, stem, ext))
                    found.Add(candidate);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
        found.Sort(StringComparer.OrdinalIgnoreCase);
        return found;
    }

    public static string Renamed(string sidecarName, string oldPhotoName, string newPhotoName)
    {
        string oldStem = Path.GetFileNameWithoutExtension(oldPhotoName);
        string newStem = Path.GetFileNameWithoutExtension(newPhotoName);
        return newStem + sidecarName[oldStem.Length..];
    }

    private static bool IsDuplicateOf(string candidateName, string stem, string ext)
    {
        string tail = ext + ".xmp";
        if (!candidateName.StartsWith(stem + "_", StringComparison.OrdinalIgnoreCase)
            || !candidateName.EndsWith(tail, StringComparison.OrdinalIgnoreCase)
            || candidateName.Length <= stem.Length + 1 + tail.Length)
            return false;
        return DuplicateNumber().IsMatch(candidateName[(stem.Length + 1)..^tail.Length]);
    }

    [GeneratedRegex(@"^\d{2,}$")]
    private static partial Regex DuplicateNumber();
}
