using System.Globalization;
using System.Text.Json;
using Deckle.Core;

namespace Deckle.Movies;

// The folders the person added, kept in one JSON file under the module's own
// data folder (<data root>\modules\movies\film-folders.json).
//
// Why not JsonSettingsStore: that primitive debounces, watches the file and
// holds a cross-process mutex, which settings edited by hand need. This list
// changes only on an explicit gesture (add or remove a folder), is written at
// once, and is read by one window, so a plain atomic write (temp file, then
// move) is the whole need.
//
// The file is written and read with Utf8JsonWriter and JsonDocument rather
// than a reflection serializer, so it stays safe to trim.
//
// A file that cannot be read is copied aside as "<name>.bad" and the store
// starts empty, so a broken file never blocks the window and nothing is lost.
public sealed class FilmFolderStore
{
    public const string FileName = "film-folders.json";

    private readonly string _path;
    private readonly TimeProvider _clock;
    private readonly List<FilmFolder> _folders = [];

    public FilmFolderStore(string moduleDirectory, TimeProvider? clock = null)
    {
        _path = System.IO.Path.Combine(moduleDirectory, FileName);
        _clock = clock ?? TimeProvider.System;
        Load();
    }

    public string FilePath => _path;

    // In the order they were added: a folder just added appears last.
    public IReadOnlyList<FilmFolder> Folders => _folders;

    public event Action? Changed;

    // Adds a folder, or returns the one already added at that path. The caller
    // gets the folder either way, so "add" on a known folder shows it.
    public FilmFolder Add(string path)
    {
        string normalized = FolderPaths.Normalize(path);
        FilmFolder? known = _folders.FirstOrDefault(f => FolderPaths.Comparer.Equals(f.Path, normalized));
        if (known is not null) return known;

        var folder = new FilmFolder(normalized, _clock.GetUtcNow());
        _folders.Add(folder);
        Save();
        DeckleMoviesSource.Log.FilmFolderAdded(_folders.Count);
        Changed?.Invoke();
        return folder;
    }

    // The added folder at exactly this path, or null.
    public FilmFolder? Find(string path)
    {
        string normalized = FolderPaths.Normalize(path);
        return _folders.FirstOrDefault(f => FolderPaths.Comparer.Equals(f.Path, normalized));
    }

    // Forgets the added folder at this path and saves at once. Only the entry
    // goes: the folder and its films stay on the disk as they are. Returns
    // false when no added folder sits at that path.
    public bool Remove(string path)
    {
        string normalized = FolderPaths.Normalize(path);
        int index = _folders.FindIndex(f => FolderPaths.Comparer.Equals(f.Path, normalized));
        if (index < 0) return false;

        _folders.RemoveAt(index);
        Save();
        DeckleMoviesSource.Log.FilmFolderRemoved(_folders.Count);
        Changed?.Invoke();
        return true;
    }

    private void Load()
    {
        if (!File.Exists(_path)) return;
        try
        {
            using JsonDocument document = JsonDocument.Parse(File.ReadAllText(_path));
            foreach (JsonElement entry in document.RootElement.GetProperty("folders").EnumerateArray())
            {
                string? path = entry.GetProperty("path").GetString();
                if (string.IsNullOrWhiteSpace(path)) continue;
                string normalized = FolderPaths.Normalize(path);
                if (_folders.Any(k => FolderPaths.Comparer.Equals(k.Path, normalized))) continue;
                _folders.Add(new FilmFolder(normalized, entry.GetProperty("added_at").GetDateTimeOffset()));
            }
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException
            or ArgumentException or NotSupportedException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            DeckleMoviesSource.Log.FilmFoldersLoadFailed(ex.GetType().Name);
            _folders.Clear();
            try { File.Copy(_path, _path + ".bad", overwrite: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    private void Save()
    {
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(_path)!);
            string tmp = _path + ".tmp";
            using (var stream = File.Create(tmp))
            using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
            {
                writer.WriteStartObject();
                writer.WriteNumber("version", 1);
                writer.WriteStartArray("folders");
                foreach (FilmFolder folder in _folders)
                {
                    writer.WriteStartObject();
                    writer.WriteString("path", folder.Path);
                    writer.WriteString("added_at", folder.AddedAt.ToString("O", CultureInfo.InvariantCulture));
                    writer.WriteEndObject();
                }
                writer.WriteEndArray();
                writer.WriteEndObject();
            }
            File.Move(tmp, _path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            DeckleMoviesSource.Log.FilmFoldersSaveFailed(ex.GetType().Name);
        }
    }
}
