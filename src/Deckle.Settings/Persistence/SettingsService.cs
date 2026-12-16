using System;
using System.Text.Json;
using Deckle.Core;

namespace Deckle.Settings;

public sealed class SettingsService
{
    private static readonly Lazy<SettingsService> _instance = new(() => new SettingsService());
    public static SettingsService Instance => _instance.Value;

    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly JsonSettingsStore<AppSettings> _store;

    public AppSettings Current => _store.Current;

    internal string ConfigPath => _store.Path;

    public event Action? Changed
    {
        add    => _store.Changed += value;
        remove => _store.Changed -= value;
    }

    private SettingsService()
    {
        _store = new JsonSettingsStore<AppSettings>(
            path:        AppPaths.SettingsFilePath,
            mutexName:   AppPaths.SettingsMutexName,
            jsonOptions: _jsonOptions,
            logInfo:     msg => DeckleSettingsSource.Log.SettingsLoaded(msg),
            logVerbose:  msg => DeckleSettingsSource.Log.SettingsLoadComplete(msg),
            logWarning:  msg => DeckleSettingsSource.Log.SettingsLoadWarning(msg),
            logError:    msg => DeckleSettingsSource.Log.SettingsLoadError(msg));
    }

    public void Save()
        => _store.Save();

    public void Flush() => _store.Flush();

    public void Reload() => _store.Reload();

    public string ResolveBackupDirectory()
    {
        string user = Current.Paths.BackupDirectory;
        if (!string.IsNullOrWhiteSpace(user))
            return user;

        return AppPaths.SettingsBackupDirectory;
    }
}
