using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using System.Xml;
using Deckle.Diagnostics;

namespace Deckle.Shell;

public static class ElevatedStartupService
{
    private const string TaskName = "Deckle";

    public static bool DefaultEnabled => false;

    public static bool IsEnabled() => Probe(out _);

    public static bool Probe(out ElevatedStartupIssue issue)
    {
        issue = ElevatedStartupIssue.None;
        try
        {
            using var proc = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName               = "schtasks.exe",
                    Arguments              = $"/Query /TN {TaskName} /XML",
                    CreateNoWindow         = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError  = true,
                    UseShellExecute        = false,
                },
            };
            proc.Start();
            string xml = proc.StandardOutput.ReadToEnd();
            proc.WaitForExit();

            if (proc.ExitCode != 0) return false;

            return Classify(xml, Environment.ProcessPath, out issue);
        }
        catch (Exception ex)
        {
            DeckleShellSource.Log.ElevatedStartupProbeFailed(ExceptionTypeName.Of(ex), ex.Message);
            return false;
        }
    }

    public static bool Enable() => TryEnable(out _);

    public static bool TryEnable(out ElevatedStartupIssue issue)
    {
        issue = ElevatedStartupIssue.None;
        string? exePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exePath))
        {
            DeckleShellSource.Log.ElevatedStartupEnableFailed("program_path_unknown", 0, "", "");
            issue = ElevatedStartupIssue.TaskFailed;
            return false;
        }

        string tmp = Path.Combine(Path.GetTempPath(), $"Deckle-task-{Guid.NewGuid():N}.xml");
        try
        {
            File.WriteAllText(tmp, BuildTaskXml(exePath), System.Text.Encoding.Unicode);

            using var proc = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName        = "schtasks.exe",
                    Arguments       = $"/Create /TN {TaskName} /XML \"{tmp}\" /F",
                    UseShellExecute = true,
                    Verb            = "runas",
                },
            };
            proc.Start();
            proc.WaitForExit();

            if (proc.ExitCode != 0)
            {
                DeckleShellSource.Log.ElevatedStartupEnableFailed("schtasks_failed", proc.ExitCode, "", "");
                issue = ElevatedStartupIssue.TaskFailed;
                return false;
            }

            AutostartService.Disable();

            DeckleShellSource.Log.ElevatedStartupEnabled();
            return true;
        }
        catch (Exception ex)
        {
            DeckleShellSource.Log.ElevatedStartupEnableFailed(FailureReason(ex), 0, ExceptionTypeName.Of(ex), ex.Message);
            issue = IssueOf(ex);
            return false;
        }
        finally
        {
            TryDeleteTemp(tmp);
        }
    }

    public static bool Disable()
    {
        if (!RemoveTask()) return false;

        AutostartService.Enable();
        return true;
    }

    internal static bool RemoveTask()
    {
        try
        {
            using var proc = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName        = "schtasks.exe",
                    Arguments       = $"/Delete /TN {TaskName} /F",
                    UseShellExecute = true,
                    Verb            = "runas",
                },
            };
            proc.Start();
            proc.WaitForExit();

            if (proc.ExitCode != 0)
            {
                DeckleShellSource.Log.ElevatedStartupDisableFailed("schtasks_failed", proc.ExitCode, "", "");
                return false;
            }

            DeckleShellSource.Log.ElevatedStartupDisabled();
            return true;
        }
        catch (Exception ex)
        {
            DeckleShellSource.Log.ElevatedStartupDisableFailed(FailureReason(ex), 0, ExceptionTypeName.Of(ex), ex.Message);
            return false;
        }
    }

    // ERROR_CANCELLED (1223) from a runas start means the person declined the UAC prompt.
    private static string FailureReason(Exception ex) =>
        IssueOf(ex) == ElevatedStartupIssue.UacDeclined ? "uac_declined" : "exception";

    internal static ElevatedStartupIssue IssueOf(Exception ex) =>
        ex is Win32Exception { NativeErrorCode: 1223 }
            ? ElevatedStartupIssue.UacDeclined
            : ElevatedStartupIssue.TaskFailed;

    internal static bool Classify(string taskXml, string? current, out ElevatedStartupIssue issue)
    {
        issue = ElevatedStartupIssue.None;
        if (string.IsNullOrWhiteSpace(current)) return false;

        try
        {
            var doc = new XmlDocument();
            doc.LoadXml(taskXml.Trim());

            var commands = doc.GetElementsByTagName("Command");
            if (commands.Count == 0) return false;

            string? command = commands[0]?.InnerText;
            if (string.IsNullOrWhiteSpace(command)) return false;

            string stored = command.Trim().Trim('"');
            if (string.Equals(stored, current, StringComparison.OrdinalIgnoreCase)) return true;

            issue = ElevatedStartupIssue.PointsElsewhere;
            return false;
        }
        catch (Exception ex)
        {
            DeckleShellSource.Log.ElevatedStartupTaskUnreadable(ExceptionTypeName.Of(ex), ex.Message);
            return false;
        }
    }

    private static string BuildTaskXml(string exePath)
    {
        string userId  = WindowsIdentity.GetCurrent().Name;
        string command = SecurityElementEscape(exePath);
        string user    = SecurityElementEscape(userId);

        return $"""
            <?xml version="1.0" encoding="UTF-16"?>
            <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
              <RegistrationInfo>
                <Description>Starts Deckle elevated at logon.</Description>
              </RegistrationInfo>
              <Triggers>
                <LogonTrigger>
                  <Enabled>true</Enabled>
                  <UserId>{user}</UserId>
                </LogonTrigger>
              </Triggers>
              <Principals>
                <Principal id="Author">
                  <UserId>{user}</UserId>
                  <LogonType>InteractiveToken</LogonType>
                  <RunLevel>HighestAvailable</RunLevel>
                </Principal>
              </Principals>
              <Settings>
                <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
                <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
                <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
                <AllowHardTerminate>true</AllowHardTerminate>
                <StartWhenAvailable>false</StartWhenAvailable>
                <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>
                <IdleSettings>
                  <StopOnIdleEnd>false</StopOnIdleEnd>
                  <RestartOnIdle>false</RestartOnIdle>
                </IdleSettings>
                <AllowStartOnDemand>true</AllowStartOnDemand>
                <Enabled>true</Enabled>
                <Hidden>false</Hidden>
                <RunOnlyIfIdle>false</RunOnlyIfIdle>
                <WakeToRun>false</WakeToRun>
                <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
                <Priority>7</Priority>
              </Settings>
              <Actions Context="Author">
                <Exec>
                  <Command>"{command}"</Command>
                </Exec>
              </Actions>
            </Task>
            """;
    }

    private static string SecurityElementEscape(string value) =>
        value.Replace("&", "&amp;")
             .Replace("<", "&lt;")
             .Replace(">", "&gt;")
             .Replace("\"", "&quot;");

    private static void TryDeleteTemp(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch (Exception ex)
        {
            DeckleShellSource.Log.ElevatedStartupTempNotDeleted(path, ExceptionTypeName.Of(ex), ex.Message);
        }
    }
}
