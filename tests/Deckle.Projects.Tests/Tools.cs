using System.Diagnostics;

namespace Deckle.Projects.Tests;

internal static class Tools
{
    public static bool GitPresent { get; } = OnPath("git.exe");

    public static bool PwshPresent { get; } = OnPath("pwsh.exe");

    private static bool OnPath(string file) =>
        (Environment.GetEnvironmentVariable("PATH") ?? "")
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Any(dir =>
            {
                try { return File.Exists(Path.Combine(dir.Trim('"'), file)); }
                catch (ArgumentException) { return false; }
            });

    public static string Git(string folder, params string[] arguments)
    {
        var start = new ProcessStartInfo("git")
        {
            WorkingDirectory = folder,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        start.Environment["GIT_CONFIG_GLOBAL"] = "/dev/null";
        foreach (string name in (string[])["GIT_AUTHOR_NAME", "GIT_AUTHOR_EMAIL", "GIT_COMMITTER_NAME", "GIT_COMMITTER_EMAIL"])
            start.Environment.Remove(name);
        foreach (string a in (string[])["-c", "user.name=Sample", "-c", "user.email=sample@example.invalid",
                     "-c", "commit.gpgsign=false", "-c", "tag.gpgsign=false", "-c", "init.defaultBranch=main"])
            start.ArgumentList.Add(a);
        foreach (string a in arguments) start.ArgumentList.Add(a);

        using Process process = Process.Start(start)!;
        string output = process.StandardOutput.ReadToEnd();
        string error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0)
            throw new InvalidOperationException($"git {string.Join(' ', arguments)} failed ({process.ExitCode}): {error}");
        return output;
    }

    public static string Repository(ScratchFolder scratch, string name)
    {
        string folder = scratch.Folder(name);
        Git(folder, "init", "-q");
        File.WriteAllText(Path.Combine(folder, "README.md"), "sample\n");
        Git(folder, "add", "README.md");
        Git(folder, "commit", "-q", "-m", "first");
        return folder;
    }
}
