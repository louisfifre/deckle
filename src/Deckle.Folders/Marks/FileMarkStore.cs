using System.Text.Json;
using System.Text.Json.Serialization;
using Deckle.Core;

namespace Deckle.Folders;

// The marks the boards draw (12.4): "Keep" (K) and "Delete" (X), and
// a photo with neither is "unmarked". Two marks only: spec, Open question 3,
// drawn A.
public enum FileMark
{
    None,
    Keep,
    Delete,
}

// The three counters above the gallery (12.4): "215 unmarked · 160 to
// keep · 37 to delete".
public readonly record struct MarkCounts(int Unmarked, int Keep, int Delete);

// The marks of one folder's files, of any type, kept in the app's own store and never next to the
// files: "Marking a file changes nothing on the disk" (spec, Behaviours). The
// directory keeps the name "photo-marks" it was first given: renaming it would
// lose the marks already given.
//
// Why not in XMP sidecars, as darktable reads them: once darktable has
// imported a photo, its database wins over the sidecar (darktable manual,
// "sidecar files"), so a mark written there after the hand-over would be
// ignored, and writing next to the photos is what the spec rules out while
// sorting. Writing the marks to XMP stays, at most, a later export.
//
// One small JSON file per folder, <module>\photo-marks\<key>.json, where the
// key is a hash of the folder's path: a mark changes on every key press while
// sorting, and rewriting one folder's few hundred entries stays cheap where a
// single file for every folder would grow without end. The file also holds
// the folder's path, so a reader can tell which folder it is for.
//
// Marks are keyed by file name inside the folder, case ignored as NTFS does.
// A photo renamed or removed outside the app loses its mark; a mark whose file
// is gone counts for nothing (Count reads the folder's current photos).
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

    // True when the file could not be read at load: it was set aside as
    // <path>.bad and the folder opened unmarked. The view says so, since the
    // counters would otherwise read 0 as if nothing had ever been marked.
    public bool LoadDamaged { get; private set; }

    // True after a Save that failed, false after one that succeeded: the marks
    // shown are then ahead of the file and are lost when the app closes.
    public bool SaveFailed { get; private set; }

    public event Action? Changed;

    // Raised when SaveFailed changes, on the thread that saved (the mark
    // queue's, a pool thread): a view marshals to its own thread.
    public event Action? SaveFailedChanged;

    public FileMark MarkOf(string fileName) => _marks.GetValueOrDefault(fileName, FileMark.None);

    // One photo or a selection of several, saved at once: one write per
    // gesture, however many photos it marks.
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

    // After the application: a recycled photo's mark goes with it, a renamed
    // photo's mark follows its new name, both in one write.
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
            DeckleFoldersSource.Log.PhotoMarksLoadFailed(ex.GetType().Name);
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
            DeckleFoldersSource.Log.PhotoMarksSaveFailed(ex.GetType().Name);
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
