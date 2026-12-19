using System.Text.Json;
using Deckle.Core;
using Deckle.Diagnostics;

namespace Deckle.Folders;

public enum PropertyView
{
    List,
    LargeRows,
}

public static class ViewPropertyId
{
    public const string Name = "name";
    public const string Modified = "modified";
    public const string Type = "type";
    public const string Size = "size";
}

public sealed class ViewProperties
{
    public const string FileName = "view-properties.json";

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
    };

    private readonly string _moduleDirectory;
    private readonly string _path;
    private readonly object _lock = new();
    private List<string> _list = [.. Defaults(PropertyView.List)];
    private List<string> _largeRows = [.. Defaults(PropertyView.LargeRows)];
    private bool _hideExtensions;

    public ViewProperties(string moduleDirectory)
    {
        _moduleDirectory = moduleDirectory;
        _path = Path.Combine(moduleDirectory, FileName);
        Load();
    }

    public string FilePath => _path;

    public event Action<PropertyView>? Changed;

    public event Action? HideExtensionsChanged;

    public bool HideExtensions
    {
        get { lock (_lock) return _hideExtensions; }
        set
        {
            lock (_lock)
            {
                if (_hideExtensions == value) return;
                _hideExtensions = value;
                Save();
            }
            HideExtensionsChanged?.Invoke();
        }
    }

    public static IReadOnlyList<string> Defaults(PropertyView view) => view switch
    {
        PropertyView.List => [ViewPropertyId.Name],
        _ => [ViewPropertyId.Type, ViewPropertyId.Size],
    };

    public static IReadOnlyList<string> Offered(ItemPropertyStore properties)
    {
        IReadOnlyList<ItemProperty> all = properties.Properties();
        return
        [
            ViewPropertyId.Modified, ViewPropertyId.Type, ViewPropertyId.Size,
            ItemProperty.MarkId, ItemProperty.TagsId, ItemProperty.DescriptionId,
            .. all.Where(p => !p.BuiltIn).Select(p => p.Id),
        ];
    }

    public IReadOnlyList<string> Of(PropertyView view)
    {
        lock (_lock) return [.. Choice(view)];
    }

    public bool Shows(PropertyView view, string id)
    {
        lock (_lock) return Choice(view).Contains(id, StringComparer.Ordinal);
    }

    public bool Add(PropertyView view, string id)
    {
        if (string.IsNullOrWhiteSpace(id) || id == ViewPropertyId.Name) return false;
        lock (_lock)
        {
            List<string> choice = Choice(view);
            if (choice.Contains(id, StringComparer.Ordinal)) return false;
            choice.Add(id);
            Save();
        }
        Changed?.Invoke(view);
        return true;
    }

    public bool Remove(PropertyView view, string id)
    {
        if (id == ViewPropertyId.Name) return false;
        lock (_lock)
        {
            if (!Choice(view).Remove(id)) return false;
            Save();
        }
        Changed?.Invoke(view);
        return true;
    }

    public bool Toggle(PropertyView view, string id)
    {
        if (Shows(view, id)) { Remove(view, id); return false; }
        return Add(view, id) || Shows(view, id);
    }

    public void Set(PropertyView view, IEnumerable<string> ids)
    {
        lock (_lock)
        {
            List<string> choice = Choice(view);
            List<string> next = Clean(view, ids);
            if (choice.SequenceEqual(next, StringComparer.Ordinal)) return;
            choice.Clear();
            choice.AddRange(next);
            Save();
        }
        Changed?.Invoke(view);
    }

    private List<string> Choice(PropertyView view) => view == PropertyView.List ? _list : _largeRows;

    private static List<string> Clean(PropertyView view, IEnumerable<string> ids)
    {
        List<string> clean = [.. ids.Select(i => (i ?? "").Trim()).Where(i => i.Length > 0 && i != ViewPropertyId.Name)
            .Distinct(StringComparer.Ordinal)];
        if (view == PropertyView.List) clean.Insert(0, ViewPropertyId.Name);
        return clean;
    }

    private void Load()
    {
        if (!File.Exists(_path))
        {
            DeckleFoldersSource.Log.ViewPropertiesDefaulted();
            return;
        }
        try
        {
            StoredFile? file = JsonSerializer.Deserialize<StoredFile>(File.ReadAllText(_path), Json);
            if (file is null) throw new JsonException("The file holds no object.");
            if (file.List is not null) _list = Clean(PropertyView.List, file.List);
            if (file.LargeRows is not null) _largeRows = Clean(PropertyView.LargeRows, file.LargeRows);
            _hideExtensions = file.HideExtensions;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            DeckleFoldersSource.Log.ViewPropertiesLoadFailed(ExceptionTypeName.Of(ex));
            _list = [.. Defaults(PropertyView.List)];
            _largeRows = [.. Defaults(PropertyView.LargeRows)];
            _hideExtensions = false;
            try { File.Copy(_path, _path + ".bad", overwrite: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    private void Save()
    {
        try
        {
            Directory.CreateDirectory(_moduleDirectory);
            string tmp = _path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(new StoredFile { List = [.. _list], LargeRows = [.. _largeRows], HideExtensions = _hideExtensions }, Json));
            File.Move(tmp, _path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            DeckleFoldersSource.Log.ViewPropertiesSaveFailed(ExceptionTypeName.Of(ex));
        }
    }

    private sealed class StoredFile
    {
        public int Version { get; set; } = 1;
        public List<string>? List { get; set; }
        public List<string>? LargeRows { get; set; }
        public bool HideExtensions { get; set; }
    }
}
