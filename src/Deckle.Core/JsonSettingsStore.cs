using System.Text.Json;

namespace Deckle.Core;

public sealed class JsonSettingsStore<T> : IDisposable where T : class, new()
{
    public static readonly TimeSpan ExternalWriteSettle = TimeSpan.FromMilliseconds(250);

    public const string BackupExtension = ".bad";

    private readonly string _path;
    private readonly string _mutexName;
    private readonly JsonSerializerOptions _jsonOptions;
    private readonly Action<string>? _logInfo;
    private readonly Action<string>? _logVerbose;
    private readonly Action<string>? _logWarning;
    private readonly Action<string>? _logError;
    private readonly Func<T, bool>? _postLoadMigration;

    private readonly object _lock = new();
    private readonly System.Threading.Timer _debounceTimer;
    private readonly System.Threading.Timer _followTimer;
    private readonly FileSystemWatcher? _watcher;
    private T _current;

    private bool _savePending;
    private int _disposed;

    private string? _lastText;

    public T Current
    {
        get { lock (_lock) return _current; }
    }

    public string Path => _path;

    public event Action? Changed;

    public JsonSettingsStore(
        string path,
        string mutexName,
        JsonSerializerOptions jsonOptions,
        Action<string>? logInfo = null,
        Action<string>? logVerbose = null,
        Action<string>? logWarning = null,
        Action<string>? logError = null,
        Func<T, bool>? postLoadMigration = null)
    {
        _path = path;
        _mutexName = mutexName;
        _jsonOptions = jsonOptions;
        _logInfo = logInfo;
        _logVerbose = logVerbose;
        _logWarning = logWarning;
        _logError = logError;
        _postLoadMigration = postLoadMigration;

        _current = Load(out bool migrated);
        _debounceTimer = new System.Threading.Timer(
            _ => Flush(), null,
            System.Threading.Timeout.Infinite,
            System.Threading.Timeout.Infinite);
        _followTimer = new System.Threading.Timer(
            _ => FollowFile(), null,
            System.Threading.Timeout.Infinite,
            System.Threading.Timeout.Infinite);

        if (migrated) Flush();

        _watcher = StartWatching();
    }

    public T Load(out bool migrated)
    {
        migrated = false;
        try
        {
            if (!File.Exists(_path))
            {
                var defaults = new T();
                _postLoadMigration?.Invoke(defaults);
                string text = JsonSerializer.Serialize(defaults, _jsonOptions);
                try
                {
                    File.WriteAllText(_path, text);
                    lock (_lock) _lastText = text;
                }
                catch (Exception writeEx) when (writeEx is IOException or UnauthorizedAccessException)
                {
                    _logWarning?.Invoke(
                        $"Settings defaults could not be written | reason=defaults_write_failed | path={_path} | ex_type={writeEx.GetType().Name} | ex_message={writeEx.Message}");
                }
                _logInfo?.Invoke("Settings initialized (defaults)");
                _logVerbose?.Invoke($"load complete | source=defaults | path={_path} | reason=file_missing");
                return defaults;
            }

            string raw = File.ReadAllText(_path);
            var parsed = Parse(raw, out migrated);
            lock (_lock) _lastText = raw;

            _logInfo?.Invoke(migrated ? "Settings loaded (migrated)" : "Settings loaded");
            _logVerbose?.Invoke(
                $"load complete | source={(migrated ? "migrated" : "disk")} | path={_path} | size_bytes={System.Text.Encoding.UTF8.GetByteCount(raw)} | migrated={migrated}");
            return parsed;
        }
        catch (Exception ex)
        {
            string backup = ex is IOException or UnauthorizedAccessException
                ? "none"
                : BackUpUnreadableFile();
            _logWarning?.Invoke(
                $"Settings file unreadable, using defaults | reason=parse_failed | source=corrupt_fallback | path={_path} | backup={backup} | ex_type={ex.GetType().Name} | ex_message={ex.Message}");
            var fallback = new T();
            _postLoadMigration?.Invoke(fallback);
            return fallback;
        }
    }

    private string BackUpUnreadableFile()
    {
        string backup = _path + BackupExtension;
        try
        {
            File.Copy(_path, backup, overwrite: true);
            return backup;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return $"failed:{ex.GetType().Name}";
        }
    }

    private T Parse(string raw, out bool migrated)
    {
        var parsed = JsonSerializer.Deserialize<T>(raw, _jsonOptions) ?? new T();
        migrated = _postLoadMigration is not null && _postLoadMigration(parsed);
        return parsed;
    }

    public void Save()
    {
        lock (_lock) _savePending = true;
        if (Volatile.Read(ref _disposed) != 0)
        {
            Flush();
            return;
        }
        _debounceTimer.Change(300, System.Threading.Timeout.Infinite);
    }

    public void Replace(T newValue)
    {
        if (newValue is null) throw new ArgumentNullException(nameof(newValue));
        lock (_lock)
        {
            _current = newValue;
        }
        Save();
    }

    public void Flush()
    {
        using var processMutex = new System.Threading.Mutex(initiallyOwned: false, _mutexName);
        bool acquired = false;
        bool saved = false;
        try
        {
            try
            {
                acquired = processMutex.WaitOne(TimeSpan.FromSeconds(2));
            }
            catch (System.Threading.AbandonedMutexException)
            {
                acquired = true;
                _logWarning?.Invoke(
                    $"Settings mutex was abandoned, recovering | reason=mutex_abandoned | path={_path}");
            }

            if (!acquired)
            {
                _logWarning?.Invoke(
                    $"Settings save skipped | reason=mutex_timeout | path={_path}");
                return;
            }

            string json;
            lock (_lock)
            {
                json = JsonSerializer.Serialize(_current, _jsonOptions);
                _savePending = false;
                _lastText = json;
            }

            string tmp = _path + ".tmp";
            File.WriteAllText(tmp, json);
            File.Move(tmp, _path, overwrite: true);
            saved = true;

            _logVerbose?.Invoke(
                $"saved to disk | path={_path} | size_bytes={System.Text.Encoding.UTF8.GetByteCount(json)}");
        }
        catch (Exception ex)
        {
            lock (_lock) _savePending = true;
            _logError?.Invoke(
                $"Settings save failed | reason=write_failed | path={_path} | ex_type={ex.GetType().Name} | ex_message={ex.Message}");
        }
        finally
        {
            if (acquired) processMutex.ReleaseMutex();
        }

        if (saved) RaiseChanged("save");
    }

    private void RaiseChanged(string trigger)
    {
        try
        {
            Changed?.Invoke();
        }
        catch (Exception ex)
        {
            _logError?.Invoke(
                $"Settings change handler failed | reason=handler_threw | trigger={trigger} | path={_path} | ex_type={ex.GetType().Name} | ex_message={ex.Message}");
        }
    }

    public void Reload()
    {
        var fresh = Load(out bool migrated);
        lock (_lock)
        {
            _current = fresh;
        }
        if (migrated) Flush();
        _logInfo?.Invoke("Settings reloaded from disk");
        _logVerbose?.Invoke($"reload complete | source=explicit | path={_path} | migrated={migrated}");
        RaiseChanged("reload");
    }

    private FileSystemWatcher? StartWatching()
    {
        string? folder = System.IO.Path.GetDirectoryName(_path);
        string name = System.IO.Path.GetFileName(_path);
        if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
        {
            _logWarning?.Invoke($"Settings file not followed | reason=folder_missing | path={_path}");
            return null;
        }

        try
        {
            var watcher = new FileSystemWatcher(folder, name)
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size,
            };
            watcher.Changed += OnFileNotified;
            watcher.Created += OnFileNotified;
            watcher.Renamed += OnFileNotified;
            watcher.Error += (_, e) =>
            {
                Exception error = e.GetException();
                _logWarning?.Invoke(
                    $"Settings file watcher failed | reason=watcher_error | path={_path} | ex_type={error.GetType().Name} | ex_message={error.Message}");
            };
            watcher.EnableRaisingEvents = true;
            return watcher;
        }
        catch (Exception ex)
        {
            _logWarning?.Invoke(
                $"Settings file not followed | reason=watcher_start_failed | path={_path} | ex_type={ex.GetType().Name} | ex_message={ex.Message}");
            return null;
        }
    }

    private void OnFileNotified(object sender, FileSystemEventArgs e)
    {
        _followTimer.Change(ExternalWriteSettle, System.Threading.Timeout.InfiniteTimeSpan);
    }

    private void FollowFile()
    {
        string? writtenBeforeRead;
        lock (_lock) writtenBeforeRead = _lastText;

        string raw;
        try
        {
            if (!File.Exists(_path)) return;
            raw = File.ReadAllText(_path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logVerbose?.Invoke(
                $"follow deferred, file busy | path={_path} | ex_type={ex.GetType().Name} | ex_message={ex.Message}");
            return;
        }

        lock (_lock)
        {
            if (raw == _lastText) return;
        }

        T parsed;
        bool migrated;
        try
        {
            parsed = Parse(raw, out migrated);
        }
        catch (Exception ex)
        {
            _logWarning?.Invoke(
                $"Settings file changed but could not be read, keeping current values | reason=parse_failed | path={_path} | ex_type={ex.GetType().Name} | ex_message={ex.Message}");
            return;
        }

        lock (_lock)
        {
            if (!string.Equals(_lastText, writtenBeforeRead, StringComparison.Ordinal)) return;

            _current = parsed;
            _lastText = raw;
        }

        _logInfo?.Invoke("Settings reloaded (file changed on disk)");
        _logVerbose?.Invoke($"follow complete | source=watcher | path={_path} | size_bytes={System.Text.Encoding.UTF8.GetByteCount(raw)} | migrated={migrated}");
        if (migrated) Flush();
        RaiseChanged("follow");
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;

        if (_watcher is not null)
        {
            _watcher.EnableRaisingEvents = false;
            _watcher.Dispose();
        }

        using var timersStopped = new ManualResetEvent(initialState: false);
        _followTimer.Dispose();
        if (_debounceTimer.Dispose(timersStopped))
            timersStopped.WaitOne(TimeSpan.FromSeconds(5));

        bool owed;
        lock (_lock) owed = _savePending;
        if (owed) Flush();
    }
}
