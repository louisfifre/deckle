using System.Globalization;
using System.Text.Json;
using Deckle.Core;
using Deckle.Diagnostics;

namespace Deckle.Movies;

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

    public IReadOnlyList<FilmFolder> Folders => _folders;

    public event Action? Changed;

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

    public FilmFolder? Find(string path)
    {
        string normalized = FolderPaths.Normalize(path);
        return _folders.FirstOrDefault(f => FolderPaths.Comparer.Equals(f.Path, normalized));
    }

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
            DeckleMoviesSource.Log.FilmFoldersLoadFailed(ExceptionTypeName.Of(ex));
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
            DeckleMoviesSource.Log.FilmFoldersSaveFailed(ExceptionTypeName.Of(ex));
        }
    }
}
