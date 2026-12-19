using System.Text.Json;
using Deckle.Core;
using Deckle.Diagnostics;

namespace Deckle.Shell.Taskbar;

internal sealed class TraySnapshotStore
{
    private const int CurrentSchema = 1;

    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly object _gate = new();
    private readonly string _path;
    private Dictionary<string, uint?> _icons;

    public static string DefaultPath => System.IO.Path.Combine(
        AppPaths.UserDataRoot, "modules", TaskbarSettingsModule.ModuleId, "tray-snapshot.json");

    public TraySnapshotStore(string path)
    {
        _path = path;
        _icons = Load(path);
    }

    public static string BackupPathOf(string path) => path + ".bak";

    public bool IsEmpty
    {
        get { lock (_gate) return _icons.Count == 0; }
    }

    public IReadOnlyDictionary<string, uint?> Entries()
    {
        lock (_gate) return new Dictionary<string, uint?>(_icons, StringComparer.OrdinalIgnoreCase);
    }

    public void Record(IReadOnlyDictionary<string, uint?> icons)
    {
        lock (_gate)
        {
            _icons = new Dictionary<string, uint?>(icons, StringComparer.OrdinalIgnoreCase);
            if (_icons.Count == 0) return;
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(_path)!);
            string json = JsonSerializer.Serialize(new SnapshotFile(CurrentSchema, _icons), _jsonOptions);
            string temp = _path + ".tmp";
            File.WriteAllText(temp, json);
            File.Move(temp, _path, overwrite: true);
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            _icons = new Dictionary<string, uint?>(StringComparer.OrdinalIgnoreCase);
            if (File.Exists(_path)) File.Delete(_path);
        }
    }

    private static Dictionary<string, uint?> Load(string path)
    {
        var empty = new Dictionary<string, uint?>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(path)) return empty;
        try
        {
            SnapshotFile? file = JsonSerializer.Deserialize<SnapshotFile>(File.ReadAllText(path), _jsonOptions);
            return file?.Icons is null ? empty : new Dictionary<string, uint?>(file.Icons, StringComparer.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            DeckleShellTaskbarSource.Log.TraySnapshotUnreadable(ExceptionTypeName.Of(ex), KeepUnreadable(path));
            return empty;
        }
    }

    private static string KeepUnreadable(string path)
    {
        try
        {
            File.Copy(path, BackupPathOf(path), overwrite: true);
            return "kept";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ExceptionTypeName.Of(ex);
        }
    }

    private sealed record SnapshotFile(int Schema, Dictionary<string, uint?> Icons);
}
