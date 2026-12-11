using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace Deckle.Projects;

public enum GitFailure
{
    None,

    NotFound,

    TimedOut,

    // Git refuses a folder owned by another account (exit 128 and a message saying so).
    DubiousOwnership,
}

public sealed record GitResult(int ExitCode, string Output, string Error, GitFailure Failure)
{
    public bool Succeeded => Failure == GitFailure.None && ExitCode == 0;

    public bool IsNotARepository =>
        Failure == GitFailure.None && ExitCode != 0
        && Error.Contains("not a git repository", StringComparison.OrdinalIgnoreCase);
}

public interface IGit
{
    Task<GitResult> RunAsync(string directory, IReadOnlyList<string> arguments, CancellationToken cancellation);
}

public sealed class GitCommand : IGit
{
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(10);

    private readonly TimeSpan _timeout;

    public GitCommand(TimeSpan? timeout = null) => _timeout = timeout ?? DefaultTimeout;

    public async Task<GitResult> RunAsync(string directory, IReadOnlyList<string> arguments, CancellationToken cancellation)
    {
        var start = new ProcessStartInfo("git")
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        start.ArgumentList.Add("-C");
        start.ArgumentList.Add(directory);
        start.ArgumentList.Add("-c");
        start.ArgumentList.Add("core.quotepath=off");
        foreach (string argument in arguments) start.ArgumentList.Add(argument);
        start.Environment["GIT_OPTIONAL_LOCKS"] = "0";
        start.Environment["GIT_TERMINAL_PROMPT"] = "0";
        start.Environment["LC_ALL"] = "C";

        Process process;
        try
        {
            process = Process.Start(start) ?? throw new InvalidOperationException("git did not start");
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            return new GitResult(-1, "", "", GitFailure.NotFound);
        }

        using (process)
        {
            process.StandardInput.Close();
            Task<string> output = process.StandardOutput.ReadToEndAsync(CancellationToken.None);
            Task<string> error = process.StandardError.ReadToEndAsync(CancellationToken.None);

            using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            limit.CancelAfter(_timeout);
            try
            {
                await process.WaitForExitAsync(limit.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                Kill(process);
                cancellation.ThrowIfCancellationRequested();
                return new GitResult(-1, "", "", GitFailure.TimedOut);
            }

            string text = await output.ConfigureAwait(false);
            string errors = await error.ConfigureAwait(false);
            if (process.ExitCode == 128 && errors.Contains("dubious ownership", StringComparison.OrdinalIgnoreCase))
                return new GitResult(process.ExitCode, text, errors, GitFailure.DubiousOwnership);
            return new GitResult(process.ExitCode, text, errors, GitFailure.None);
        }
    }

    private static void Kill(Process process)
    {
        try { process.Kill(entireProcessTree: true); }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception) { }
    }
}
