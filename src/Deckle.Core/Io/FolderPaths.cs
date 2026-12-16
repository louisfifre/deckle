namespace Deckle.Core;

public static class FolderPaths
{
    public static StringComparer Comparer => StringComparer.OrdinalIgnoreCase;

    public static string Normalize(string path)
    {
        string full = System.IO.Path.GetFullPath(path);
        return System.IO.Path.TrimEndingDirectorySeparator(full);
    }

    public static bool AreSame(string a, string b) =>
        string.Equals(Normalize(a), Normalize(b), StringComparison.OrdinalIgnoreCase);

    public static bool IsInside(string root, string path)
    {
        string r = Normalize(root);
        string p = Normalize(path);
        if (string.Equals(r, p, StringComparison.OrdinalIgnoreCase)) return true;
        string prefix = r.EndsWith(System.IO.Path.DirectorySeparatorChar) ? r : r + System.IO.Path.DirectorySeparatorChar;
        return p.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }

    public static string DisplayName(string path)
    {
        string n = Normalize(path);
        string name = System.IO.Path.GetFileName(n);
        return name.Length > 0 ? name : n.TrimEnd(System.IO.Path.DirectorySeparatorChar);
    }
}
