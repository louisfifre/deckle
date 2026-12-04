using System.Text.Json;
using Deckle.Core;

namespace Deckle.Folders;

// The two displays whose properties the person chooses (spec, "Looking at
// files" 1 to 3): the list's columns and the line under the name in the large
// rows. The gallery shows none.
public enum PropertyView
{
    List,
    LargeRows,
}

// The ids of the properties a view can show. The built-in ones of the item
// store keep their own ids (ItemProperty.MarkId, TagsId, DescriptionId) and so
// do the properties of the person's own; these are the three the files carry
// by themselves, which the item store knows nothing of, and the name.
public static class ViewPropertyId
{
    public const string Name = "name";
    public const string Modified = "modified";
    public const string Type = "type";
    public const string Size = "size";
}

// The properties each view shows (and the gallery's one option, HideExtensions), per view an ordered set of ids, kept in
// every folder and across restarts: a small JSON, <module>\view-properties.json,
// written whole to a temporary file then moved over the old one, so a crash
// leaves the old file or the new, never half of one.
//
// The list always starts with Name, which cannot be removed; the large rows
// carry the name on their own first line, so it is never one of their
// properties. A property added goes to the end. A file missing, or one that
// cannot be read, gives the defaults and is logged once, when the store is
// built; one that cannot be read is set aside as <path>.bad first, so the next
// save does not overwrite what could be recovered by hand. An id the file
// holds that the engine no longer offers (a property of the person's own that
// is gone) is kept, since the store does not know the person's properties; the
// interface shows only the ids it can name.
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

    // Raised after a view's choice changed and was saved (or the save failed:
    // the choice holds until the process ends).
    public event Action<PropertyView>? Changed;

    // Raised after the gallery's option changed and was saved.
    public event Action? HideExtensionsChanged;

    // The gallery's option (spec, "Looking at files" 4): the names under the
    // tiles go without their extension. Off until the person turns it on, and
    // kept in the same file as the views' properties.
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

    // What a view shows before the person chooses: the list, the name alone;
    // the large rows, the type and the size.
    public static IReadOnlyList<string> Defaults(PropertyView view) => view switch
    {
        PropertyView.List => [ViewPropertyId.Name],
        _ => [ViewPropertyId.Type, ViewPropertyId.Size],
    };

    // Every property a view can show, in the order a menu lists them: the three
    // of the file, then Mark, Tags, Description and the person's own. Name is
    // not among them; the list's menu shows it apart.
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

    // The ids the view shows, in order. The list's start with Name.
    public IReadOnlyList<string> Of(PropertyView view)
    {
        lock (_lock) return [.. Choice(view)];
    }

    public bool Shows(PropertyView view, string id)
    {
        lock (_lock) return Choice(view).Contains(id, StringComparer.Ordinal);
    }

    // Adds the property at the end. False when the view already shows it, or
    // the id is empty or is Name (the list holds it from the start; the large
    // rows never do).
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

    // Takes the property off. False when the view does not show it, and for
    // Name, which the list keeps.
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

    // Shows the property if it was not shown, hides it if it was. The result
    // is whether it is shown now.
    public bool Toggle(PropertyView view, string id)
    {
        if (Shows(view, id)) { Remove(view, id); return false; }
        return Add(view, id) || Shows(view, id);
    }

    // Replaces the whole choice: the ids as given, in order, once each; Name
    // first in the list and never in the large rows.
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
            DeckleFoldersSource.Log.ViewPropertiesLoadFailed(ex.GetType().Name);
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
            DeckleFoldersSource.Log.ViewPropertiesSaveFailed(ex.GetType().Name);
        }
    }

    // The file's shape: the ids of each view, in order.
    private sealed class StoredFile
    {
        public int Version { get; set; } = 1;
        public List<string>? List { get; set; }
        public List<string>? LargeRows { get; set; }
        public bool HideExtensions { get; set; }
    }
}
