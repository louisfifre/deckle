using System.Text.Json;
using Deckle.Core;

namespace Deckle.Folders;

// The properties of files and folders (glossary: Property, Label, Tag): the
// properties the person defined, the labels each Labels property has offered,
// and the values per item path. Kept in the module's own store, never beside
// the item, as the marks are: <module>\item-properties.json, plain JSON a
// person or an agent can read and write.
//
// Description and Mark are not copied here: their data stays where it was
// (the descriptions' and the marks' per-folder files), and this store reads
// and writes it through ItemDescriptionStore and FileMarkStore, found from
// the item's parent folder. Only Tags and the person's own properties live in
// this file.
//
// A Labels property keeps one list of every label given anywhere, offered
// again in alphabetical order (culture-aware, case ignored). A label given
// under another case reuses the one in the list. A label nobody carries any
// more stays in the list: the simplest reading, and what the person typed
// once is worth offering again.
//
// A file that cannot be read is set aside as <path>.bad and the store starts
// empty, as the mark store does, so the next save does not overwrite what
// could be recovered by hand.
public sealed class ItemPropertyStore
{
    public const string FileName = "item-properties.json";

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
    };
    private static readonly StringComparer LabelOrder = StringComparer.CurrentCultureIgnoreCase;

    private readonly string _moduleDirectory;
    private readonly string _path;
    private readonly Func<string, FileMarkStore> _marksOf;
    private readonly Func<string, ItemDescriptionStore> _descriptionsOf;
    private readonly object _lock = new();

    private readonly List<ItemProperty> _own = [];
    private readonly Dictionary<string, List<string>> _offered = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Dictionary<string, List<string>>> _values = new(FolderPaths.Comparer);

    // marksOf and descriptionsOf give the stores of a folder; by default each
    // call opens the folder's file afresh. The interface passes its own, so
    // that a mark made in a gallery and a mark read here are the same.
    public ItemPropertyStore(
        string moduleDirectory,
        Func<string, FileMarkStore>? marksOf = null,
        Func<string, ItemDescriptionStore>? descriptionsOf = null)
    {
        _moduleDirectory = moduleDirectory;
        _path = Path.Combine(moduleDirectory, FileName);
        _marksOf = marksOf ?? (folder => new FileMarkStore(moduleDirectory, folder));
        _descriptionsOf = descriptionsOf ?? (folder => new ItemDescriptionStore(moduleDirectory, folder));
        Load();
    }

    public string FilePath => _path;

    // The path of the item that changed.
    public event Action<string>? Changed;

    // Raised when a property of the person's own is created.
    public event Action? PropertiesChanged;

    // The built-in properties then the person's own, in the order they are
    // offered. Mark is listed here; Read leaves it out for a folder.
    public IReadOnlyList<ItemProperty> Properties()
    {
        lock (_lock) return [ItemProperty.Description, ItemProperty.Tags, .. _own, ItemProperty.Mark];
    }

    // Creates a property of the person's own, always of kind Labels. The name
    // is trimmed and unique ignoring case; empty, or equal to a built-in name,
    // it is refused.
    public ItemProperty? Create(string name, out PropertyRefusal refusal)
    {
        string trimmed = (name ?? "").Trim();
        ItemProperty created;
        int count;
        lock (_lock)
        {
            if (trimmed.Length == 0) { refusal = PropertyRefusal.EmptyName; return null; }
            if (IsBuiltInName(trimmed)) { refusal = PropertyRefusal.BuiltInName; return null; }
            if (_own.Any(p => string.Equals(p.Name, trimmed, StringComparison.OrdinalIgnoreCase)))
            {
                refusal = PropertyRefusal.NameTaken;
                return null;
            }
            created = new ItemProperty("p-" + Guid.NewGuid().ToString("N")[..12], trimmed, PropertyKind.Labels, false);
            _own.Add(created);
            count = _own.Count;
            Save();
        }
        DeckleFoldersSource.Log.ItemPropertyCreated(count);
        refusal = PropertyRefusal.None;
        PropertiesChanged?.Invoke();
        return created;
    }

    // Every label given anywhere under the property, in the stable order.
    public IReadOnlyList<string> LabelsOffered(string propertyId)
    {
        lock (_lock)
        {
            if (propertyId == ItemProperty.MarkId) return [MarkLabels.Keep, MarkLabels.Delete];
            return _offered.TryGetValue(propertyId, out List<string>? labels) ? [.. labels] : [];
        }
    }

    // The labels the item carries under a Labels property, in the stable
    // order; empty for any other property. For the bar's filter and grouping,
    // which ask for every item of a folder: one lookup in memory each.
    public IReadOnlyList<string> LabelsOf(string path, string propertyId)
    {
        string key = FolderPaths.Normalize(path);
        lock (_lock)
        {
            return _values.TryGetValue(key, out Dictionary<string, List<string>>? item)
                && item.TryGetValue(propertyId, out List<string>? carried) ? [.. carried] : [];
        }
    }

    // The Labels properties, Tags first then the person's own by name
    // (culture-aware, case ignored): what the bar can filter and group by.
    public IReadOnlyList<ItemProperty> LabelsProperties()
    {
        lock (_lock)
            return [ItemProperty.Tags, .. _own.Where(p => p.Kind == PropertyKind.Labels)
                .OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)];
    }

    // Gives the item a label of a Labels property; the label that exists under
    // another case is reused. Returns the label as kept, or null when refused:
    // an empty label, or a property that is not a Labels property.
    public string? AddLabel(string path, string propertyId, string label)
    {
        string trimmed = (label ?? "").Trim();
        if (trimmed.Length == 0) return null;
        string key = FolderPaths.Normalize(path);
        string kept;
        lock (_lock)
        {
            if (!IsLabelsProperty(propertyId)) return null;
            if (!_offered.TryGetValue(propertyId, out List<string>? offered)) _offered[propertyId] = offered = [];
            kept = offered.FirstOrDefault(l => string.Equals(l, trimmed, StringComparison.OrdinalIgnoreCase)) ?? trimmed;
            if (!offered.Contains(kept)) { offered.Add(kept); Sort(offered); }

            if (!_values.TryGetValue(key, out Dictionary<string, List<string>>? item)) _values[key] = item = new(StringComparer.Ordinal);
            if (!item.TryGetValue(propertyId, out List<string>? carried)) item[propertyId] = carried = [];
            if (carried.Contains(kept)) return kept;
            carried.Add(kept);
            Sort(carried);
            Save();
        }
        Changed?.Invoke(key);
        return kept;
    }

    // Takes a label off the item. It stays in the offered list.
    public bool RemoveLabel(string path, string propertyId, string label)
    {
        string key = FolderPaths.Normalize(path);
        lock (_lock)
        {
            if (!_values.TryGetValue(key, out Dictionary<string, List<string>>? item)) return false;
            if (!item.TryGetValue(propertyId, out List<string>? carried)) return false;
            int at = carried.FindIndex(l => string.Equals(l, (label ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
            if (at < 0) return false;
            carried.RemoveAt(at);
            if (carried.Count == 0) item.Remove(propertyId);
            if (item.Count == 0) _values.Remove(key);
            Save();
        }
        Changed?.Invoke(key);
        return true;
    }

    // After a renaming: the labels of a renamed file follow it to its new path.
    // Its mark and description follow through their own stores (PhotoRenamer).
    public void Renamed(IEnumerable<(string From, string To)> moved)
    {
        var changed = new List<string>();
        lock (_lock)
        {
            foreach ((string from, string to) in moved)
            {
                string target = FolderPaths.Normalize(to);
                if (!_values.Remove(FolderPaths.Normalize(from), out Dictionary<string, List<string>>? item)) continue;
                _values[target] = item;
                changed.Add(target);
            }
            if (changed.Count == 0) return;
            Save();
        }
        foreach (string path in changed) Changed?.Invoke(path);
    }

    public void Removed(IEnumerable<string> paths)
    {
        var changed = new List<string>();
        lock (_lock)
        {
            foreach (string path in paths)
            {
                string key = FolderPaths.Normalize(path);
                if (_values.Remove(key)) changed.Add(key);
            }
            if (changed.Count == 0) return;
            Save();
        }
        foreach (string path in changed) Changed?.Invoke(path);
    }

    // The mark of a file: Keep or Delete, one at most; None clears it. A
    // folder takes none (false), as does a path with no folder above it.
    public bool SetMark(string path, FileMark mark)
    {
        if (IsFolder(path) || !Split(path, out string folder, out string name)) return false;
        _marksOf(folder).Mark(name, mark);
        Changed?.Invoke(FolderPaths.Normalize(path));
        return true;
    }

    // What the person typed: it replaces any description and is theirs. Empty
    // text removes it. Text equal to the description that stands (trimmed) is
    // no change: a description a model wrote keeps saying so until the person
    // changes it, so leaving the box without a keystroke must not claim it.
    // False for a path with no folder above it.
    public bool SetDescription(string path, string text, DateTimeOffset writtenAt)
    {
        if (!Split(path, out string folder, out string name)) return false;
        ItemDescriptionStore store = _descriptionsOf(folder);
        string trimmed = (text ?? "").Trim();
        if (store.DescriptionOf(name) is { } standing
            ? string.Equals(standing.Text.Trim(), trimmed, StringComparison.Ordinal)
            : trimmed.Length == 0)
        {
            return true;
        }
        store.SetTyped(name, trimmed, writtenAt);
        Changed?.Invoke(FolderPaths.Normalize(path));
        return true;
    }

    // What a model wrote: it keeps its model's name.
    public bool SetDescription(string path, PhotoDescription description)
    {
        if (!Split(path, out string folder, out string name)) return false;
        _descriptionsOf(folder).Set(name, description);
        Changed?.Invoke(FolderPaths.Normalize(path));
        return true;
    }

    // The single read for the interface and for agents: the groups of
    // property values of one item. The first group holds Description, Tags,
    // the person's properties and, for a file, Mark: a folder has none.
    // Properties without a value are listed too, flagged empty.
    public IReadOnlyList<PropertyGroup> Read(string path)
    {
        string key = FolderPaths.Normalize(path);
        bool folder = IsFolder(key);
        bool placed = Split(key, out string parent, out string name);

        PhotoDescription? description = placed ? _descriptionsOf(parent).DescriptionOf(name) : null;
        FileMark mark = placed && !folder ? _marksOf(parent).MarkOf(name) : FileMark.None;

        var values = new List<ItemPropertyValue>();
        lock (_lock)
        {
            _values.TryGetValue(key, out Dictionary<string, List<string>>? item);
            foreach (ItemProperty property in Properties())
            {
                switch (property.Kind)
                {
                    case PropertyKind.Text:
                        values.Add(new ItemPropertyValue(property, description?.Text, [], description?.Model ?? "", description is not null));
                        break;
                    case PropertyKind.Mark:
                        if (folder) break;
                        string? label = MarkLabels.Of(mark);
                        values.Add(new ItemPropertyValue(property, null, label is null ? [] : [label], "", label is not null));
                        break;
                    default:
                        IReadOnlyList<string> carried = item is not null && item.TryGetValue(property.Id, out List<string>? l) ? [.. l] : [];
                        values.Add(new ItemPropertyValue(property, null, carried, "", carried.Count > 0));
                        break;
                }
            }
        }
        return [new PropertyGroup(PropertyGroup.PropertiesId, values)];
    }

    // The read of several items at once, for a selection: one group, as Read
    // gives for one item, with a Labels property holding the labels any of
    // them carries, the mark when every file among them carries the same one
    // (a folder has none, so it is left out; with no file the property is
    // not listed), and the description empty, since one text cannot stand for
    // several items (the interface edits it for one item only).
    public IReadOnlyList<PropertyGroup> ReadMany(IReadOnlyList<string> paths)
    {
        if (paths.Count == 1) return Read(paths[0]);
        var reads = paths.Select(p => Read(p).Single().Properties).ToList();
        var values = new List<ItemPropertyValue>();
        foreach (ItemProperty property in Properties())
        {
            List<ItemPropertyValue> mine = [.. reads.Select(r => r.FirstOrDefault(v => v.Property.Id == property.Id)).OfType<ItemPropertyValue>()];
            switch (property.Kind)
            {
                case PropertyKind.Text:
                    values.Add(new ItemPropertyValue(property, null, [], "", false));
                    break;
                case PropertyKind.Mark:
                    if (mine.Count == 0) break;
                    string? shared = mine[0].Labels.FirstOrDefault();
                    bool same = shared is not null && mine.All(v => v.Labels.Count == 1 && v.Labels[0] == shared);
                    values.Add(new ItemPropertyValue(property, null, same ? [shared!] : [], "", same));
                    break;
                default:
                    List<string> union = [.. mine.SelectMany(v => v.Labels).Distinct(StringComparer.Ordinal)];
                    Sort(union);
                    values.Add(new ItemPropertyValue(property, null, union, "", union.Count > 0));
                    break;
            }
        }
        return [new PropertyGroup(PropertyGroup.PropertiesId, values)];
    }

    private bool IsLabelsProperty(string propertyId) =>
        propertyId == ItemProperty.TagsId || _own.Any(p => p.Id == propertyId);

    private static bool IsBuiltInName(string name) =>
        new[] { ItemProperty.Description, ItemProperty.Tags, ItemProperty.Mark }
            .Any(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));

    private static bool IsFolder(string path) => Directory.Exists(path);

    private static bool Split(string path, out string folder, out string name)
    {
        string full = FolderPaths.Normalize(path);
        folder = Path.GetDirectoryName(full) ?? "";
        name = Path.GetFileName(full);
        return folder.Length > 0 && name.Length > 0;
    }

    private static void Sort(List<string> labels) =>
        labels.Sort((a, b) => { int c = LabelOrder.Compare(a, b); return c != 0 ? c : string.CompareOrdinal(a, b); });

    private void Load()
    {
        if (!File.Exists(_path)) return;
        try
        {
            var file = JsonSerializer.Deserialize<StoredFile>(File.ReadAllText(_path), Json);
            foreach (StoredProperty p in file?.Properties ?? [])
            {
                if (string.IsNullOrWhiteSpace(p.Id) || string.IsNullOrWhiteSpace(p.Name)) continue;
                if (_own.Any(o => o.Id == p.Id)) continue;
                _own.Add(new ItemProperty(p.Id, p.Name.Trim(), PropertyKind.Labels, false));
            }
            foreach ((string id, List<string> labels) in file?.Labels ?? [])
            {
                if (!IsLabelsProperty(id)) continue;
                foreach (string label in labels ?? []) Offer(id, label);
            }
            foreach ((string itemPath, Dictionary<string, List<string>> byProperty) in file?.Items ?? [])
            {
                if (string.IsNullOrWhiteSpace(itemPath)) continue;
                string key = FolderPaths.Normalize(itemPath);
                foreach ((string id, List<string> labels) in byProperty ?? [])
                {
                    if (!IsLabelsProperty(id)) continue;
                    foreach (string label in labels ?? [])
                    {
                        string? kept = Offer(id, label);
                        if (kept is null) continue;
                        if (!_values.TryGetValue(key, out Dictionary<string, List<string>>? item)) _values[key] = item = new(StringComparer.Ordinal);
                        if (!item.TryGetValue(id, out List<string>? carried)) item[id] = carried = [];
                        if (!carried.Contains(kept)) { carried.Add(kept); Sort(carried); }
                    }
                }
            }
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            DeckleFoldersSource.Log.ItemPropertiesLoadFailed(ex.GetType().Name);
            _own.Clear();
            _offered.Clear();
            _values.Clear();
            try { File.Copy(_path, _path + ".bad", overwrite: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    // Adds a label to the offered list, reusing one that differs by case.
    private string? Offer(string propertyId, string label)
    {
        string trimmed = (label ?? "").Trim();
        if (trimmed.Length == 0) return null;
        if (!_offered.TryGetValue(propertyId, out List<string>? offered)) _offered[propertyId] = offered = [];
        string kept = offered.FirstOrDefault(l => string.Equals(l, trimmed, StringComparison.OrdinalIgnoreCase)) ?? trimmed;
        if (!offered.Contains(kept)) { offered.Add(kept); Sort(offered); }
        return kept;
    }

    private void Save()
    {
        try
        {
            Directory.CreateDirectory(_moduleDirectory);
            var file = new StoredFile();
            foreach (ItemProperty p in _own) file.Properties.Add(new StoredProperty { Id = p.Id, Name = p.Name });
            foreach ((string id, List<string> labels) in _offered) file.Labels[id] = [.. labels];
            foreach ((string itemPath, Dictionary<string, List<string>> byProperty) in _values)
            {
                file.Items[itemPath] = byProperty.ToDictionary(kv => kv.Key, kv => kv.Value.ToList());
            }
            string tmp = _path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(file, Json));
            File.Move(tmp, _path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            DeckleFoldersSource.Log.ItemPropertiesSaveFailed(ex.GetType().Name);
        }
    }

    // The file's shape: "properties" lists the person's own (id and name),
    // "labels" the offered labels per property id ("tags" or an id from
    // "properties"), "items" the labels each path carries per property id.
    // Descriptions and marks are not here: see the class header.
    private sealed class StoredFile
    {
        public int Version { get; set; } = 1;
        public List<StoredProperty> Properties { get; set; } = [];
        public SortedDictionary<string, List<string>> Labels { get; set; } = new(StringComparer.Ordinal);
        public SortedDictionary<string, Dictionary<string, List<string>>> Items { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }

    private sealed class StoredProperty
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
    }
}
