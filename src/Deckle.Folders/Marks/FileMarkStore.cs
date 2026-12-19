using System.Text.Json;
using System.Text.Json.Serialization;
using Deckle.Core;
using Deckle.Diagnostics;

namespace Deckle.Folders;

public enum FileMark
{
    None,
    Keep,
    Delete,
}

public readonly record struct MarkCounts(int Unmarked, int Keep, int Delete);

public sealed class FileMarkStore
{
    public const string DirectoryName = "photo-marks";

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private readonly string _path;
    private readonly Dictionary<string, FileMark> _marks = new(StringComparer.OrdinalIgnoreCase);

    public FileMarkStore(string moduleDirectory, string folder)
    {
        Folder = FolderPaths.Normalize(folder);
        _path = Path.Combine(moduleDirectory, DirectoryName, FolderDataKey.Of(Folder) + ".json");
        Load();
    }

    public string Folder { get; }

    public string FilePath => _path;

    public bool LoadDamaged { get; private set; }

    public bool SaveFailed { get; private set; }

    public event Action? Changed;

    public event Action? SaveFailedChanged;

    public FileMark MarkOf(string fileName) => _marks.GetValueOrDefault(fileName, FileMark.None);

    public void Mark(string fileName, FileMark mark) => Mark([fileName], mark);

    public void Mark(IEnumerable<string> fileNames, FileMark mark)
    {
        bool changed = false;
        foreach (string name in fileNames) changed |= SetOne(name, mark);
        if (!changed) return;
        Save();
        Changed?.Invoke();
    }

    public MarkCounts Count(IEnumerable<PhotoFile> photos)
    {
        int unmarked = 0, keep = 0, delete = 0;
        foreach (PhotoFile photo in photos)
        {
            switch (MarkOf(photo.Name))
            {
                case FileMark.Keep: keep++; break;
                case FileMark.Delete: delete++; break;
                default: unmarked++; break;
            }
        }
        return new MarkCounts(unmarked, keep, delete);
    }

    internal void Settle(IEnumerable<string> removed, IEnumerable<(string From, string To)> renamed)
    {
        bool changed = false;
        foreach (string name in removed) changed |= _marks.Remove(name);
        foreach ((string from, string to) in renamed)
        {
            if (!_marks.Remove(from, out FileMark mark)) continue;
            _marks[to] = mark;
            changed = true;
        }
        if (!changed) return;
        Save();
        Changed?.Invoke();
    }

    private bool SetOne(string fileName, FileMark mark)
    {
        if (mark == FileMark.None) return _marks.Remove(fileName);
        if (_marks.TryGetValue(fileName, out FileMark known) && known == mark) return false;
        _marks[fileName] = mark;
        return true;
    }

    private void Load()
    {
        if (!File.Exists(_path)) return;
        try
        {
            var file = JsonSerializer.Deserialize<StoredFile>(File.ReadAllText(_path), Json);
            foreach ((string name, FileMark mark) in file?.Marks ?? [])
            {
                if (mark != FileMark.None && !string.IsNullOrWhiteSpace(name)) _marks[name] = mark;
            }
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            DeckleFoldersSource.Log.PhotoMarksLoadFailed(ExceptionTypeName.Of(ex));
            LoadDamaged = true;
            _marks.Clear();
            try { File.Copy(_path, _path + ".bad", overwrite: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    private void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            var file = new StoredFile
            {
                Folder = Folder,
                Marks = new SortedDictionary<string, FileMark>(_marks, StringComparer.OrdinalIgnoreCase),
            };
            string tmp = _path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(file, Json));
            File.Move(tmp, _path, overwrite: true);
            SetSaveFailed(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            DeckleFoldersSource.Log.PhotoMarksSaveFailed(ExceptionTypeName.Of(ex));
            SetSaveFailed(true);
        }
    }

    private void SetSaveFailed(bool failed)
    {
        if (SaveFailed == failed) return;
        SaveFailed = failed;
        SaveFailedChanged?.Invoke();
    }

    private sealed class StoredFile
    {
        public int Version { get; set; } = 1;
        public string Folder { get; set; } = "";
        public SortedDictionary<string, FileMark> Marks { get; set; } = [];
    }
}
