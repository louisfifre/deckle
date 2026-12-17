using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Deckle.Core;
using Deckle.Diagnostics;

namespace Deckle.Settings;

public static class SettingsBackupService
{
    private const string FilenamePrefix = "settings-";
    private const string FilenameExtension = ".json";
    private const string FilenameTimestampFormat = "yyyyMMdd-HHmmss";
    private const string PartialSuffix = ".partial";
    private const string ShellFileName = "settings.json";
    private const string ModuleFileName = "settings.json";
    private const string ModulesFolderName = "modules";

    public static string GetDirectory() => SettingsService.Instance.ResolveBackupDirectory();

    public static BackupInfo? CreateBackup()
    {
        try
        {
            SettingsService.Instance.Flush();

            return CreateSnapshot(
                SettingsService.Instance.ConfigPath,
                AppPaths.ModulesDirectory,
                GetDirectory(),
                DateTimeOffset.Now);
        }
        catch (Exception ex)
        {
            DeckleSettingsSource.Log.BackupFailed(ExceptionTypeName.Of(ex), ex.Message);
            return null;
        }
    }

    internal static BackupInfo? CreateSnapshot(
        string shellFile, string modulesDirectory, string backupDirectory, DateTimeOffset stamp)
    {
        string? staging = null;
        try
        {
            if (!File.Exists(shellFile))
            {
                DeckleSettingsSource.Log.BackupSkippedSourceMissing();
                DeckleSettingsSource.Log.BackupSkippedSourceMissingDetail(shellFile);
                return null;
            }

            Directory.CreateDirectory(backupDirectory);

            string name = FilenamePrefix
                + stamp.ToString(FilenameTimestampFormat, CultureInfo.InvariantCulture);
            string destination = Path.Combine(backupDirectory, name);
            if (Directory.Exists(destination) || File.Exists(destination + FilenameExtension))
                throw new IOException($"A backup named '{name}' already exists.");

            staging = destination + PartialSuffix;
            if (Directory.Exists(staging)) Directory.Delete(staging, recursive: true);
            Directory.CreateDirectory(staging);

            File.Copy(shellFile, Path.Combine(staging, ShellFileName));

            foreach (string moduleFile in EnumerateModuleFiles(modulesDirectory))
            {
                string id = Path.GetFileName(Path.GetDirectoryName(moduleFile)!);
                string target = Path.Combine(staging, ModulesFolderName, id);
                Directory.CreateDirectory(target);
                File.Copy(moduleFile, Path.Combine(target, ModuleFileName));
            }

            Directory.Move(staging, destination);
            staging = null;

            DeckleSettingsSource.Log.BackupCreated();
            DeckleSettingsSource.Log.BackupCreatedDetail(destination);
            return new BackupInfo(destination, stamp);
        }
        catch (Exception ex)
        {
            DeckleSettingsSource.Log.BackupFailed(ExceptionTypeName.Of(ex), ex.Message);
            return null;
        }
        finally
        {
            if (staging is not null)
            {
                try { Directory.Delete(staging, recursive: true); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    DeckleSettingsSource.Log.CleanupFailedDetail("delete_backup_staging", ExceptionTypeName.Of(ex), ex.Message);
                }
            }
        }
    }

    private static IEnumerable<string> EnumerateModuleFiles(string modulesDirectory)
    {
        if (!Directory.Exists(modulesDirectory)) yield break;
        foreach (string dir in Directory.EnumerateDirectories(modulesDirectory))
        {
            string file = Path.Combine(dir, ModuleFileName);
            if (File.Exists(file)) yield return file;
        }
    }

    public static IReadOnlyList<BackupInfo> ListBackups() => ListSnapshots(GetDirectory());

    internal static IReadOnlyList<BackupInfo> ListSnapshots(string dir)
    {
        try
        {
            if (!Directory.Exists(dir))
                return Array.Empty<BackupInfo>();

            var items = new List<BackupInfo>();

            foreach (string path in Directory.EnumerateDirectories(dir, FilenamePrefix + "*"))
            {
                if (TryParseTimestamp(path, isFolder: true, out DateTimeOffset stamp)
                    && File.Exists(Path.Combine(path, ShellFileName)))
                    items.Add(new BackupInfo(path, stamp));
            }

            foreach (string path in Directory.EnumerateFiles(dir, FilenamePrefix + "*" + FilenameExtension))
            {
                if (TryParseTimestamp(path, isFolder: false, out DateTimeOffset stamp))
                    items.Add(new BackupInfo(path, stamp));
                else
                    items.Add(new BackupInfo(path, new DateTimeOffset(File.GetLastWriteTime(path))));
            }

            return items
                .OrderByDescending(b => b.Timestamp)
                .ToList();
        }
        catch (Exception ex)
        {
            DeckleSettingsSource.Log.BackupListFailed(ExceptionTypeName.Of(ex), ex.Message);
            return Array.Empty<BackupInfo>();
        }
    }

    public static bool RestoreFromBackup(string backupPath)
    {
        bool ok = RestoreSnapshot(
            backupPath,
            SettingsService.Instance.ConfigPath,
            AppPaths.ModulesDirectory,
            out bool shellReplaced);

        if (shellReplaced)
        {
            try
            {
                SettingsService.Instance.Reload();
            }
            catch (Exception ex)
            {
                DeckleSettingsSource.Log.RestoreFailed("reload_failed", ExceptionTypeName.Of(ex), ex.Message);
                return false;
            }
        }

        if (ok)
        {
            DeckleSettingsSource.Log.RestoredFromBackup();
            DeckleSettingsSource.Log.RestoredFromBackupDetail(backupPath);
        }
        return ok;
    }

    internal static bool RestoreSnapshot(
        string backupPath, string shellFile, string modulesDirectory, out bool shellReplaced)
    {
        shellReplaced = false;
        var staged = new List<(string Temp, string Destination)>();
        try
        {
            bool isFolder = Directory.Exists(backupPath);
            if (string.IsNullOrWhiteSpace(backupPath) || (!isFolder && !File.Exists(backupPath)))
            {
                DeckleSettingsSource.Log.RestoreSkippedSnapshotMissing();
                DeckleSettingsSource.Log.RestoreSkippedSnapshotMissingDetail(backupPath ?? "(null)");
                return false;
            }

            var plan = new List<(string Source, string Destination)>();
            if (isFolder)
            {
                string shellSource = Path.Combine(backupPath, ShellFileName);
                if (File.Exists(shellSource)) plan.Add((shellSource, shellFile));

                string modulesSource = Path.Combine(backupPath, ModulesFolderName);
                if (Directory.Exists(modulesSource))
                {
                    foreach (string dir in Directory.EnumerateDirectories(modulesSource))
                    {
                        string source = Path.Combine(dir, ModuleFileName);
                        if (!File.Exists(source)) continue;
                        string id = Path.GetFileName(dir);
                        plan.Add((source, Path.Combine(modulesDirectory, id, ModuleFileName)));
                    }
                }
            }
            else
            {
                plan.Add((backupPath, shellFile));
            }

            if (plan.Count == 0)
            {
                DeckleSettingsSource.Log.RestoreFailed(
                    "snapshot_empty", nameof(InvalidDataException), "The backup holds no settings file.");
                return false;
            }

            foreach (var (source, _) in plan)
            {
                try
                {
                    JsonDocument.Parse(File.ReadAllBytes(source)).Dispose();
                }
                catch (JsonException ex)
                {
                    DeckleSettingsSource.Log.RestoreFailed("snapshot_invalid", ExceptionTypeName.Of(ex), ex.Message);
                    return false;
                }
            }

            foreach (var (source, destination) in plan)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                string tmp = destination + ".restore.tmp";
                File.Copy(source, tmp, overwrite: true);
                staged.Add((tmp, destination));
            }

            foreach (var (tmp, destination) in staged.ToList())
            {
                File.Move(tmp, destination, overwrite: true);
                staged.Remove((tmp, destination));
                if (string.Equals(destination, shellFile, StringComparison.OrdinalIgnoreCase))
                    shellReplaced = true;
            }

            return true;
        }
        catch (Exception ex)
        {
            DeckleSettingsSource.Log.RestoreFailed("copy_failed", ExceptionTypeName.Of(ex), ex.Message);
            return false;
        }
        finally
        {
            foreach (var (tmp, _) in staged)
            {
                try { File.Delete(tmp); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    DeckleSettingsSource.Log.CleanupFailedDetail("delete_restore_tmp", ExceptionTypeName.Of(ex), ex.Message);
                }
            }
        }
    }

    private static bool TryParseTimestamp(string fullPath, bool isFolder, out DateTimeOffset stamp)
    {
        stamp = default;
        string name = isFolder ? Path.GetFileName(fullPath) : Path.GetFileNameWithoutExtension(fullPath);
        if (!name.StartsWith(FilenamePrefix, StringComparison.Ordinal)) return false;

        string token = name.Substring(FilenamePrefix.Length);
        if (DateTime.TryParseExact(token,
                FilenameTimestampFormat,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeLocal,
                out DateTime parsed))
        {
            stamp = new DateTimeOffset(parsed);
            return true;
        }
        return false;
    }
}

public sealed record BackupInfo(string Path, DateTimeOffset Timestamp)
{
    public string DisplayName => Timestamp.LocalDateTime.ToString("g");
}