using System.Text.Json;

namespace Deckle.Browser;

/// <summary>A search engine: its name and its search address, in which
/// <c>%s</c> stands for the words searched. Google is the one built in.</summary>
public sealed record SearchEngine(string Name, string Address, bool IsBuiltIn = false);

/// <summary>Why an engine was refused when it was added.</summary>
public enum SearchEngineProblem
{
    /// <summary>Nothing: the engine was added.</summary>
    None,
    NameMissing,
    NameTaken,
    /// <summary>The address has no <c>%s</c> for the words.</summary>
    AddressWithoutWords,
    /// <summary>The address is not an https address.</summary>
    AddressNotHttps,
}

// The engines the address field can search with. Plain state, no window: a
// built-in Google that is the default and cannot be removed, the engines a
// person added by a name and an address with %s, and which of them is the
// default. A search is the default engine's address with the words
// URL-encoded where %s stands. Saved as JSON by SearchEnginesStore.
public sealed class SearchEngines
{
    public const string GoogleName = "Google";
    public const string GoogleAddress = "https://www.google.com/search?q=%s";
    public const string WordsPlaceholder = "%s";

    private static readonly SearchEngine Google = new(GoogleName, GoogleAddress, IsBuiltIn: true);

    private readonly List<SearchEngine> _added = [];
    private SearchEngine _default = Google;

    /// <summary>Raised after the list or the default changed.</summary>
    public event EventHandler? Changed;

    /// <summary>Google first, then the engines added, in the order they were added.</summary>
    public IReadOnlyList<SearchEngine> All => [Google, .. _added];

    public SearchEngine Default => _default;

    /// <summary>True while anything differs from a browser nobody set: an
    /// engine other than Google is the default.</summary>
    public bool DefaultDiffers => _default != Google;

    /// <summary>Adds an engine, or says why not. The name and the address are
    /// trimmed; a name already taken (any case) is refused.</summary>
    public SearchEngineProblem Add(string name, string address)
    {
        SearchEngineProblem problem = Check(name, address, out string cleanName, out string cleanAddress);
        if (problem != SearchEngineProblem.None) return problem;
        _added.Add(new SearchEngine(cleanName, cleanAddress));
        Changed?.Invoke(this, EventArgs.Empty);
        return SearchEngineProblem.None;
    }

    /// <summary>The refusal an engine would meet, without adding it.</summary>
    public SearchEngineProblem Check(string name, string address) => Check(name, address, out _, out _);

    private SearchEngineProblem Check(string name, string address, out string cleanName, out string cleanAddress)
    {
        cleanName = (name ?? "").Trim();
        cleanAddress = (address ?? "").Trim();
        if (cleanName.Length == 0) return SearchEngineProblem.NameMissing;
        string taken = cleanName;
        if (All.Any(e => string.Equals(e.Name, taken, StringComparison.OrdinalIgnoreCase))) return SearchEngineProblem.NameTaken;
        if (!cleanAddress.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return SearchEngineProblem.AddressNotHttps;
        if (!cleanAddress.Contains(WordsPlaceholder, StringComparison.Ordinal)) return SearchEngineProblem.AddressWithoutWords;
        // The address with its words in place must still be an https address.
        if (!Uri.TryCreate(cleanAddress.Replace(WordsPlaceholder, "x", StringComparison.Ordinal), UriKind.Absolute, out Uri? probe)
            || probe.Scheme != Uri.UriSchemeHttps || probe.Host.Length == 0) return SearchEngineProblem.AddressNotHttps;
        return SearchEngineProblem.None;
    }

    /// <summary>Removes an engine that was added; Google stays. The default
    /// goes back to Google when it was the one removed. False when nothing
    /// was removed.</summary>
    public bool Remove(string name)
    {
        SearchEngine? engine = _added.FirstOrDefault(e => string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase));
        if (engine is null) return false;
        _added.Remove(engine);
        if (_default == engine) _default = Google;
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    /// <summary>Makes the engine of this name the default. False when there is none.</summary>
    public bool SetDefault(string name)
    {
        SearchEngine? engine = All.FirstOrDefault(e => string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase));
        if (engine is null) return false;
        if (_default == engine) return true;
        _default = engine;
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    /// <summary>The default is Google again; the engines added stay.</summary>
    public void ResetDefault() => SetDefault(GoogleName);

    /// <summary>The page the default engine searches for these words: its
    /// address with the words URL-encoded where %s stands.</summary>
    public Uri AddressFor(string words) => AddressFor(_default, words);

    public static Uri AddressFor(SearchEngine engine, string words) =>
        new(engine.Address.Replace(WordsPlaceholder, Uri.EscapeDataString(words ?? ""), StringComparison.Ordinal));

    // Used by SearchEnginesStore: an engine as it was saved, refused as Add refuses it.
    internal void Restore(string? name, string? address)
    {
        if (name is null || address is null) return;
        if (Check(name, address, out string cleanName, out string cleanAddress) == SearchEngineProblem.None)
            _added.Add(new SearchEngine(cleanName, cleanAddress));
    }

    internal void RestoreDefault(string? name)
    {
        if (name is null) return;
        SearchEngine? engine = All.FirstOrDefault(e => string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase));
        if (engine is not null) _default = engine;
    }
}

// Saves and loads SearchEngines as JSON in a given file, as SessionStore does:
// the write goes to a temp file then replaces the target; a missing, damaged
// or unreadable file is Google alone, never an exception, and an engine in it
// that Add would refuse is left out.
public static class SearchEnginesStore
{
    private sealed record Entry(string? Name, string? Address);

    private sealed record Document(List<Entry>? Engines, string? Default);

    public static void Save(SearchEngines engines, string path)
    {
        var document = new Document(
            [.. engines.All.Where(e => !e.IsBuiltIn).Select(e => new Entry(e.Name, e.Address))],
            engines.Default.Name);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(document));
        File.Move(temp, path, overwrite: true);
    }

    public static SearchEngines Load(string path)
    {
        var engines = new SearchEngines();
        try
        {
            if (!File.Exists(path)) return engines;
            Document? document = JsonSerializer.Deserialize<Document>(File.ReadAllText(path));
            if (document is null) return engines;
            foreach (Entry e in document.Engines ?? []) engines.Restore(e?.Name, e?.Address);
            engines.RestoreDefault(document.Default);
            return engines;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException
                                       or NotSupportedException or ArgumentException)
        {
            return new SearchEngines();
        }
    }
}
