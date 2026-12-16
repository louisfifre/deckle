namespace Deckle.Security;

public static class UserProfilePath
{
    public static string Mask(string path)
    {
        string full = System.IO.Path.GetFullPath(path);
        foreach ((string variable, Environment.SpecialFolder folder) in Roots)
        {
            string root = Environment.GetFolderPath(folder);
            if (root.Length > 0 && StartsWithFolder(full, root))
                return variable + full[root.Length..];
        }
        return full;
    }

    private static readonly (string, Environment.SpecialFolder)[] Roots =
    [
        ("%LOCALAPPDATA%", Environment.SpecialFolder.LocalApplicationData),
        ("%APPDATA%", Environment.SpecialFolder.ApplicationData),
        ("%USERPROFILE%", Environment.SpecialFolder.UserProfile),
    ];

    private static bool StartsWithFolder(string full, string root)
        => full.StartsWith(root, StringComparison.OrdinalIgnoreCase)
           && (full.Length == root.Length
               || full[root.Length] == System.IO.Path.DirectorySeparatorChar);
}