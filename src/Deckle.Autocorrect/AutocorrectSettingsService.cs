using System.Text.Json;
using Deckle.Core;

namespace Deckle.Autocorrect;

public sealed class AutocorrectSettingsService
{
    private static readonly Lazy<AutocorrectSettingsService> _instance =
        new(() => new AutocorrectSettingsService());
    public static AutocorrectSettingsService Instance => _instance.Value;

    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly JsonSettingsStore<AutocorrectSettings> _store;

    private readonly object _writeLock = new();

    public AutocorrectSettings Current => _store.Current;

    public string Path => _store.Path;

    public event Action? Changed
    {
        add    => _store.Changed += value;
        remove => _store.Changed -= value;
    }

    private AutocorrectSettingsService()
    {
        string path = System.IO.Path.Combine(
            AppPaths.UserDataRoot, "modules", "autocorrect", "settings.json");
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        SeedIfMissing(path, SystemLanguages.Current);

        _store = new JsonSettingsStore<AutocorrectSettings>(
            path:        path,
            mutexName:   $"{AppPaths.AppFolderName}-Settings-Autocorrect-Save",
            jsonOptions: _jsonOptions,
            logWarning:  DeckleAutocorrectSource.Log.SettingsLoadWarning,
            logError:    DeckleAutocorrectSource.Log.SettingsLoadError);
    }

    public static bool SeedIfMissing(string path, IReadOnlySet<string> systemLanguages)
    {
        if (File.Exists(path)) return false;
        try
        {
            string json = JsonSerializer.Serialize(
                AutocorrectSettings.CreateDefault(systemLanguages), _jsonOptions);
            File.WriteAllText(path, json);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public void Save()                            => _store.Save();
    public void Flush()                           => _store.Flush();
    public void Reload()                          => _store.Reload();
    public void Replace(AutocorrectSettings next) => _store.Replace(next);

    public void SetEnabled(bool enabled)
    {
        lock (_writeLock)
        {
            Current.Enabled = enabled;
            Save();
        }
    }

    public void SetParagraphCorrection(bool enabled)
    {
        lock (_writeLock)
        {
            Current.ParagraphCorrection = enabled;
            Save();
        }
    }

    public void SetDecision(string process, bool enabled)
    {
        if (string.IsNullOrEmpty(process)) return;
        lock (_writeLock)
        {
            var s = Current;
            s.Apps = AutocorrectSettings.WithDecision(s.Apps, process, enabled);
            Save();
        }
    }

    public void SetDomainPackActive(string packId, bool active)
    {
        if (string.IsNullOrEmpty(packId)) return;
        lock (_writeLock)
        {
            var s = Current;
            s.DomainPacks = AutocorrectSettings.WithDomainPack(s.DomainPacks, packId, active);
            Save();
        }
    }

    public string? ExcludeWord(string? word)
    {
        string? normalized = AutocorrectSettings.NormalizeExcludedWord(word);
        if (normalized is null) return null;

        lock (_writeLock)
        {
            var s = Current;
            s.ExcludedWords = AutocorrectSettings.WithExclusion(s.ExcludedWords, normalized);
            Save();
        }
        return normalized;
    }

    public void IncludeWord(string word)
    {
        string? normalized = AutocorrectSettings.NormalizeExcludedWord(word);
        if (normalized is null) return;

        lock (_writeLock)
        {
            var s = Current;
            if (!s.ExcludedWords.Contains(normalized, StringComparer.Ordinal)) return;
            s.ExcludedWords = AutocorrectSettings.WithoutExclusion(s.ExcludedWords, normalized);
            Save();
        }
    }

    public void RemoveDecision(string process)
    {
        if (string.IsNullOrEmpty(process)) return;
        lock (_writeLock)
        {
            var s = Current;
            if (!s.Apps.ContainsKey(process)) return;
            s.Apps = AutocorrectSettings.WithoutDecision(s.Apps, process);
            Save();
        }
    }
}
