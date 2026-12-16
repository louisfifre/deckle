using System.Diagnostics;
using Deckle.Installer;

// A window must be serviced on its creating thread, so the message loop runs on the main thread.
CliArgs cli = CliArgs.Parse(args);
string mode = cli.Uninstall ? "uninstall" : "install";

InstallLog.Info(
    $"Installer starting | mode={mode} | assume_yes={cli.AssumeYes} | exe={Environment.ProcessPath}");
var clock = Stopwatch.StartNew();
string outcome = "failed";
int exitCode = 1;
try
{
    exitCode = cli.Uninstall
        ? Uninstaller.Run(cli)
        : InstallFlow.Run(cli);
    outcome = InstallLog.Cancelled ? "cancelled" : exitCode == 0 ? "completed" : "failed";
    return exitCode;
}
catch (Exception ex)
{
    InstallLog.Error($"Installer crashed | reason=unhandled_exception | {InstallLog.Cause(ex)}");
    throw;
}
finally
{
    InstallLog.Info(
        $"Installer finished | mode={mode} | outcome={outcome} | exit_code={exitCode} | elapsed_ms={clock.ElapsedMilliseconds}");
}
