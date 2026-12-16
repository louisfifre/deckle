using System.Text.Json;
using Deckle.Diagnostics;

namespace Deckle.Paste;

public sealed class PasteFolderStore
{
    public const string FileName = "paste-folder.json";

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    private readonly string _path;

    public PasteFolderStore(string dataDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);
        _path = Path.Combine(dataDirectory, FileName);
        Load();
    }

    public string FilePath => _path;

    public string? Folder { get; private set; }

    public bool SetFolder(string folder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        Folder = folder;
        bool persisted = Save();
        DecklePasteSource.Log.FolderChosen();
        return persisted;
    }

    private void Load()
    {
        if (!File.Exists(_path)) return;
        try
        {
            var file = JsonSerializer.Deserialize<StoredFile>(File.ReadAllText(_path), Json);
            Folder = string.IsNullOrWhiteSpace(file?.Folder) ? null : file.Folder;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            DecklePasteSource.Log.FolderLoadFailed(ExceptionTypeName.Of(ex));
            Folder = null;
            try { File.Copy(_path, _path + ".bad", overwrite: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    private bool Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            string tmp = _path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(new StoredFile { Folder = Folder }, Json));
            File.Move(tmp, _path, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            DecklePasteSource.Log.FolderSaveFailed(ExceptionTypeName.Of(ex));
            return false;
        }
    }

    private sealed class StoredFile
    {
        public int Version { get; set; } = 1;
        public string? Folder { get; set; }
    }
}
