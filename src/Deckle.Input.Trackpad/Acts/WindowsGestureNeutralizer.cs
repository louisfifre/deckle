using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using Deckle.Diagnostics;
using Microsoft.Win32;
using Deckle.Core;

namespace Deckle.Input.Trackpad;

// Windows reserves the native three-finger gestures; the six PrecisionTouchPad DWORDs must be 0 for Deckle's drag.
public static class WindowsGestureNeutralizer
{
    private const string KeyPath =
        @"Software\Microsoft\Windows\CurrentVersion\PrecisionTouchPad";

    private static readonly string[] ValueNames =
    {
        "ThreeFingerSlideEnabled",
        "ThreeFingerTapEnabled",
        "ThreeFingerUp",
        "ThreeFingerDown",
        "ThreeFingerLeft",
        "ThreeFingerRight",
    };

    private const string BackupFileName = "gesture-backup.json";

    private sealed record GestureBackup(Dictionary<string, int?> Values);

    private static string DefaultBackupPath() =>
        Path.Combine(AppPaths.GetModuleDirectory("trackpad"), BackupFileName);

    public static bool TryNeutralize() => TryNeutralize(KeyPath, DefaultBackupPath);

    public static bool TryRestore() => TryRestore(KeyPath, DefaultBackupPath);

    public static bool AreNeutralized() => AreNeutralized(KeyPath);

    public static bool HasBackup() => HasBackup(DefaultBackupPath);

    internal static bool TryNeutralize(string keyPath, Func<string> backupPathOf)
    {
        try
        {
            string backupPath = backupPathOf();
            if (!File.Exists(backupPath))
            {
                var backup = ReadCurrentValues(keyPath);
                PersistBackup(backup, backupPath);
                DeckleTrackpadSource.Log.GesturesNeutralizedDetail(SummarizeBackup(backup));
            }

            using var key = Registry.CurrentUser.CreateSubKey(keyPath, writable: true);
            if (key is null)
            {
                DeckleTrackpadSource.Log.GestureWriteFailed("neutralize", "key_unavailable", "", "");
                return false;
            }

            foreach (string name in ValueNames)
                key.SetValue(name, 0, RegistryValueKind.DWord);

            DeckleTrackpadSource.Log.GesturesNeutralized();
            return true;
        }
        catch (Exception ex)
        {
            DeckleTrackpadSource.Log.GestureWriteFailed(
                "neutralize", "write_threw", ExceptionTypeName.Of(ex), ex.Message);
            return false;
        }
    }

    internal static bool TryRestore(string keyPath, Func<string> backupPathOf)
    {
        try
        {
            string backupPath = backupPathOf();
            if (!File.Exists(backupPath))
                return false;

            string json = File.ReadAllText(backupPath);
            var backup = JsonSerializer.Deserialize<GestureBackup>(json);
            if (backup?.Values is null)
            {
                DeckleTrackpadSource.Log.GestureWriteFailed("restore", "backup_malformed", "", "");
                return false;
            }

            using var key = Registry.CurrentUser.CreateSubKey(keyPath, writable: true);
            if (key is null)
            {
                DeckleTrackpadSource.Log.GestureWriteFailed("restore", "key_unavailable", "", "");
                return false;
            }

            foreach (string name in ValueNames)
            {
                if (!backup.Values.TryGetValue(name, out int? saved))
                    continue;

                if (saved is null)
                    key.DeleteValue(name, throwOnMissingValue: false);
                else
                    key.SetValue(name, saved.Value, RegistryValueKind.DWord);
            }

            File.Delete(backupPath);
            DeckleTrackpadSource.Log.GesturesRestored();
            return true;
        }
        catch (Exception ex)
        {
            DeckleTrackpadSource.Log.GestureWriteFailed(
                "restore", "write_threw", ExceptionTypeName.Of(ex), ex.Message);
            return false;
        }
    }

    internal static bool AreNeutralized(string keyPath)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(keyPath, writable: false);
            if (key is null) return false;

            foreach (string name in ValueNames)
            {
                if (key.GetValue(name) is not int v || v != 0)
                    return false;
            }
            return true;
        }
        catch (Exception ex)
        {
            DeckleTrackpadSource.Log.GestureStateUnreadable(
                "are_neutralized", ExceptionTypeName.Of(ex), ex.Message);
            return false;
        }
    }

    internal static bool HasBackup(Func<string> backupPathOf)
    {
        try
        {
            return File.Exists(backupPathOf());
        }
        catch (Exception ex)
        {
            DeckleTrackpadSource.Log.GestureStateUnreadable(
                "has_backup", ExceptionTypeName.Of(ex), ex.Message);
            return false;
        }
    }

    private static GestureBackup ReadCurrentValues(string keyPath)
    {
        var values = new Dictionary<string, int?>(ValueNames.Length);
        using var key = Registry.CurrentUser.OpenSubKey(keyPath, writable: false);
        foreach (string name in ValueNames)
        {
            object? raw = key?.GetValue(name);
            values[name] = raw is int v ? v : null;
        }
        return new GestureBackup(values);
    }

    private static void PersistBackup(GestureBackup backup, string backupPath)
    {
        string json = JsonSerializer.Serialize(
            backup, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(backupPath, json);
    }

    private static string SummarizeBackup(GestureBackup backup)
    {
        var sb = new StringBuilder();
        bool first = true;
        foreach (string name in ValueNames)
        {
            if (!first) sb.Append(' ');
            first = false;
            backup.Values.TryGetValue(name, out int? v);
            sb.Append(name).Append('=').Append(v is null ? "null" : v.Value.ToString());
        }
        return sb.ToString();
    }
}
