using System.Diagnostics;

namespace Deckle.Projects;

internal static class SampleGit
{
    private const string FixedDate = "2026-11-09T18:00:00+00:00";
    private const string SampleName = "Sample";
    private const string SampleEmail = "sample@example.invalid";

    public static bool IsAvailable { get; } = ProbeAvailability();

    internal readonly record struct Outcome(bool Succeeded, string Error);

    public static bool Run(string folder, params string[] arguments) => Execute(folder, arguments).Succeeded;

    private static Outcome Execute(string folder, string[] arguments)
    {
        var start = new ProcessStartInfo("git")
        {
            WorkingDirectory = folder,
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
        };
        foreach (string argument in (string[])["-c", $"user.name={SampleName}", "-c", $"user.email={SampleEmail}",
                     "-c", "commit.gpgsign=false", "-c", "tag.gpgsign=false", "-c", "init.defaultBranch=main"])
            start.ArgumentList.Add(argument);
        foreach (string argument in arguments) start.ArgumentList.Add(argument);
        Isolate(start.Environment);

        try
        {
            using Process process = Process.Start(start)!;
            process.StandardInput.Close();
            process.StandardOutput.ReadToEndAsync();
            Task<string> error = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(TimeSpan.FromSeconds(30)))
            {
                try { process.Kill(entireProcessTree: true); }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
                return new Outcome(false, "git did not answer within 30 s");
            }
            return new Outcome(process.ExitCode == 0, error.Result.Trim());
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return new Outcome(false, ex.Message);
        }
    }

    internal static void Isolate(IDictionary<string, string?> environment)
    {
        foreach (string inherited in (string[])["GIT_DIR", "GIT_WORK_TREE", "GIT_INDEX_FILE", "GIT_COMMON_DIR",
                     "GIT_OBJECT_DIRECTORY", "GIT_ALTERNATE_OBJECT_DIRECTORIES", "GIT_CONFIG_PARAMETERS", "GIT_CONFIG_COUNT"])
            environment.Remove(inherited);
        environment["GIT_CONFIG_GLOBAL"] = OperatingSystem.IsWindows() ? "NUL" : "/dev/null";
        environment["GIT_CONFIG_NOSYSTEM"] = "1";
        environment["GIT_AUTHOR_NAME"] = SampleName;
        environment["GIT_AUTHOR_EMAIL"] = SampleEmail;
        environment["GIT_COMMITTER_NAME"] = SampleName;
        environment["GIT_COMMITTER_EMAIL"] = SampleEmail;
        environment["GIT_AUTHOR_DATE"] = FixedDate;
        environment["GIT_COMMITTER_DATE"] = FixedDate;
        environment["GIT_TERMINAL_PROMPT"] = "0";
    }

    public static void InitializeAndCommit(string folder, params string[] tags)
    {
        if (!IsAvailable) return;
        Require(folder, "init", "-q");
        Require(folder, "add", "-A");
        Require(folder, "commit", "-q", "--no-verify", "-m", "Initial sample commit");
        foreach (string tag in tags) Require(folder, "tag", tag);
    }

    private static void Require(string folder, params string[] arguments)
    {
        Outcome outcome = Execute(folder, arguments);
        if (!outcome.Succeeded)
            throw new InvalidOperationException(
                $"The sample repository {Path.GetFileName(folder)} could not be made: git {arguments[0]} failed"
                + (outcome.Error.Length > 0 ? $" ({OneLine(outcome.Error)})." : "."));
    }

    private static string OneLine(string text)
    {
        string flat = string.Join(' ', text.Split((char[])['\r', '\n', ' ', '\t'], StringSplitOptions.RemoveEmptyEntries));
        return flat.Length <= 300 ? flat : flat[..300] + "…";
    }

    private static bool ProbeAvailability()
    {
        var start = new ProcessStartInfo("git", "--version")
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        try
        {
            using Process process = Process.Start(start)!;
            process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            return process.ExitCode == 0;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return false;
        }
    }
}
