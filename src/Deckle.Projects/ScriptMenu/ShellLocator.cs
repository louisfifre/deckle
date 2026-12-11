namespace Deckle.Projects;

public static class ShellLocator
{
    public static string? Find(IEnumerable<string>? pathDirectories = null)
    {
        string[] directories = [.. pathDirectories ?? Environment.GetEnvironmentVariable("PATH")?
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries) ?? []];

        return FindIn(directories, "pwsh.exe") ?? FindIn(directories, "powershell.exe");
    }

    private static string? FindIn(string[] directories, string file)
    {
        foreach (string directory in directories)
        {
            try
            {
                string candidate = Path.Combine(directory.Trim().Trim('"'), file);
                if (File.Exists(candidate)) return candidate;
            }
            catch (ArgumentException)
            {
            }
        }
        return null;
    }
}
