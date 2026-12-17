using System;
using Deckle.Diagnostics;
using Microsoft.Win32;

namespace Deckle.Shell;

public static class AutostartService
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName  = "Deckle";

    public static bool DefaultEnabled => false;

    public static bool IsEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
            if (key?.GetValue(ValueName) is not string s) return false;
            return IsOwnedByCurrentExe(s);
        }
        catch (Exception ex)
        {
            DeckleShellSource.Log.AutostartProbeFailed(ExceptionTypeName.Of(ex), ex.Message);
            return false;
        }
    }

    public static bool Enable()
    {
        string? exePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exePath))
        {
            DeckleShellSource.Log.AutostartEnableSkipped();
            return false;
        }

        string command = $"\"{exePath}\"";

        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);
            if (key is null)
            {
                DeckleShellSource.Log.AutostartEnableFailedAcl();
                DeckleShellSource.Log.AutostartEnableFailedAclDetail(RunKeyPath);
                return false;
            }
            key.SetValue(ValueName, command, RegistryValueKind.String);
            DeckleShellSource.Log.AutostartEnabled();
            DeckleShellSource.Log.AutostartEnabledDetail(command);
            return true;
        }
        catch (Exception ex)
        {
            DeckleShellSource.Log.AutostartEnableFailed(ExceptionTypeName.Of(ex), ex.Message);
            return false;
        }
    }

    public static bool Disable()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
            if (key is null)
            {
                return true;
            }
            if (key.GetValue(ValueName) is string s && !IsOwnedByCurrentExe(s))
            {
                DeckleShellSource.Log.AutostartDisableSkipped();
                return true;
            }
            key.DeleteValue(ValueName, throwOnMissingValue: false);
            DeckleShellSource.Log.AutostartDisabled();
            return true;
        }
        catch (Exception ex)
        {
            DeckleShellSource.Log.AutostartDisableFailed(ExceptionTypeName.Of(ex), ex.Message);
            return false;
        }
    }

    private static string? ExtractExePath(string command)
    {
        if (string.IsNullOrWhiteSpace(command)) return null;
        command = command.Trim();
        if (command.StartsWith('"'))
        {
            int end = command.IndexOf('"', 1);
            return end < 0 ? null : command.Substring(1, end - 1);
        }
        int space = command.IndexOf(' ');
        return space < 0 ? command : command[..space];
    }

    private static bool IsOwnedByCurrentExe(string? command)
    {
        if (string.IsNullOrWhiteSpace(command)) return false;
        string? stored = ExtractExePath(command);
        if (string.IsNullOrWhiteSpace(stored)) return false;
        string? current = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(current)) return false;
        return string.Equals(stored, current, StringComparison.OrdinalIgnoreCase);
    }
}
