using System.Text.Json;

namespace Deckle.Browser;

public sealed record SearchEngine(string Name, string Address, bool IsBuiltIn = false);

public enum SearchEngineProblem
{
    None,
    NameMissing,
    NameTaken,
    AddressWithoutWords,
    AddressNotHttps,
}

public sealed class SearchEngines
{
    public const string GoogleName = "Google";
    public const string GoogleAddress = "https://www.google.com/search?q=%s";
    public const string WordsPlaceholder = "%s";

    private static readonly SearchEngine Google = new(GoogleName, GoogleAddress, IsBuiltIn: true);

    private readonly List<SearchEngine> _added = [];
    private SearchEngine _default = Google;

    public event EventHandler? Changed;

    public IReadOnlyList<SearchEngine> All => [Google, .. _added];

    public SearchEngine Default => _default;

    public bool DefaultDiffers => _default != Google;

    public SearchEngineProblem Add(string name, string address)
    {
        SearchEngineProblem problem = Check(name, address, out string cleanName, out string cleanAddress);
        if (problem != SearchEngineProblem.None) return problem;
        _added.Add(new SearchEngine(cleanName, cleanAddress));
        Changed?.Invoke(this, EventArgs.Empty);
        return SearchEngineProblem.None;
    }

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
        if (!Uri.TryCreate(cleanAddress.Replace(WordsPlaceholder, "x", StringComparison.Ordinal), UriKind.Absolute, out Uri? probe)
            || probe.Scheme != Uri.UriSchemeHttps || probe.Host.Length == 0) return SearchEngineProblem.AddressNotHttps;
        return SearchEngineProblem.None;
    }

    public bool Remove(string name)
    {
        SearchEngine? engine = _added.FirstOrDefault(e => string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase));
        if (engine is null) return false;
        _added.Remove(engine);
        if (_default == engine) _default = Google;
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public bool SetDefault(string name)
    {
        SearchEngine? engine = All.FirstOrDefault(e => string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase));
        if (engine is null) return false;
        if (_default == engine) return true;
        _default = engine;
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public void ResetDefault() => SetDefault(GoogleName);

    public Uri AddressFor(string words) => AddressFor(_default, words);

    public static Uri AddressFor(SearchEngine engine, string words) =>
        new(engine.Address.Replace(WordsPlaceholder, Uri.EscapeDataString(words ?? ""), StringComparison.Ordinal));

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
