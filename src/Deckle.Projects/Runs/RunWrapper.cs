using System.Text;

namespace Deckle.Projects;

public sealed record RunWrapperInput(
    string Title,
    string RunFolder,
    string Shell,
    string MenuScript,
    string ActionId,
    string? Variant);

public static class RunWrapper
{
    public const string StartedFile = "started.txt";
    public const string ResultFile = "result.txt";
    private const string ResultTemporaryFile = "result.tmp";

    public static string Build(RunWrapperInput input)
    {
        string started = Quote(Path.Combine(input.RunFolder, StartedFile));
        string temporary = Quote(Path.Combine(input.RunFolder, ResultTemporaryFile));
        string result = Quote(Path.Combine(input.RunFolder, ResultFile));
        string run = $"& {Quote(input.Shell)} -NoProfile -ExecutionPolicy Bypass -File {Quote(input.MenuScript)} -Run {Quote(input.ActionId)}";
        if (input.Variant is not null) run += $" -Variant {Quote(input.Variant)}";

        return string.Join("\n",
            $"$Host.UI.RawUI.WindowTitle = {Quote(input.Title)}",
            $"[IO.File]::WriteAllText({started}, [string]$PID)",
            run,
            "$code = $LASTEXITCODE; if ($null -eq $code) { $code = 0 }",
            $"[IO.File]::WriteAllText({temporary}, [string]$code); Move-Item {temporary} {result} -Force",
            "Write-Host ''; Write-Host \"Finished with exit code $code. Press any key to close this window.\"",
            "try { [void][Console]::ReadKey($true) } catch { }",
            "exit 0");
    }

    public static string BuildMenu(string shell, string menuScript) =>
        $"& {Quote(shell)} -NoProfile -ExecutionPolicy Bypass -File {Quote(menuScript)}";

    // PowerShell reads U+2018, U+2019, U+201A and U+201B as single quotes: double them all in single-quoted strings.
    public static string Quote(string value)
    {
        var text = new StringBuilder(value.Length + 2).Append('\'');
        foreach (char c in value)
        {
            text.Append(c);
            if (c is '\'' or '‘' or '’' or '‚' or '‛') text.Append(c);
        }
        return text.Append('\'').ToString();
    }

    public static string Encode(string script) => Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
}
