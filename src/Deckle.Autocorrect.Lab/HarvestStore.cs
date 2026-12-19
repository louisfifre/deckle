using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Deckle.Diagnostics;

namespace Deckle.Autocorrect.Lab;

internal sealed class HarvestStore : IDisposable
{
    private const int DebounceMs = 1000;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly string _path;
    private readonly object _lock = new();
    private readonly object _flushLock = new();
    private readonly Func<DateTimeOffset> _clock;
    private readonly System.Threading.Timer _debounce;
    private readonly HarvestData _data;
    private bool _dirty;

    public HarvestStore(string path, Func<DateTimeOffset>? clock = null)
    {
        _path = path;
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
        _data = Load(path);
        _debounce = new System.Threading.Timer(
            _ => Flush(), null,
            System.Threading.Timeout.Infinite,
            System.Threading.Timeout.Infinite);
    }

    public string Path => _path;

    public void RecordEdit(string original, string replacement)
    {
        lock (_lock)
        {
            _data.RecordEdit(original, replacement, _clock());
            _dirty = true;
        }
        Save();
    }

    public void RecordUnknownWord(string word)
    {
        lock (_lock)
        {
            _data.RecordUnknownWord(word, _clock());
            _dirty = true;
        }
        Save();
    }

    public (IReadOnlyList<HarvestedEdit> Edits, IReadOnlyList<HarvestedWord> Words) Snapshot()
    {
        lock (_lock)
            return (
                _data.Edits.OrderByDescending(e => e.Count).ThenBy(e => e.Original, StringComparer.Ordinal).ToList(),
                _data.UnknownWords.OrderByDescending(w => w.Count).ThenBy(w => w.Word, StringComparer.Ordinal).ToList());
    }

    public void Purge()
    {
        lock (_lock)
        {
            _data.Edits.Clear();
            _data.UnknownWords.Clear();
            _dirty = true;
        }
        Flush();
    }

    private void Save() => _debounce.Change(DebounceMs, System.Threading.Timeout.Infinite);

    public void Flush()
    {
        lock (_flushLock)
        {
            string json;
            lock (_lock)
            {
                if (!_dirty) return;
                json = JsonSerializer.Serialize(_data, JsonOptions);
                _dirty = false;
            }

            try
            {
                byte[] plain = Encoding.UTF8.GetBytes(json);
                byte[] cipher = ProtectedData.Protect(plain, optionalEntropy: null, DataProtectionScope.CurrentUser);

                string tmp = _path + ".tmp";
                File.WriteAllBytes(tmp, cipher);
                File.Move(tmp, _path, overwrite: true);
            }
            catch (Exception ex)
            {
                lock (_lock) _dirty = true;
                Console.Error.WriteLine($"harvest: save failed: {ExceptionTypeName.Of(ex)}: {ex.Message}");
            }
        }
    }

    private static HarvestData Load(string path)
    {
        try
        {
            if (!File.Exists(path))
                return new HarvestData();

            byte[] cipher = File.ReadAllBytes(path);
            byte[] plain = ProtectedData.Unprotect(cipher, optionalEntropy: null, DataProtectionScope.CurrentUser);
            string json = Encoding.UTF8.GetString(plain);
            return JsonSerializer.Deserialize<HarvestData>(json, JsonOptions) ?? new HarvestData();
        }
        catch
        {
            return new HarvestData();
        }
    }

    public void Dispose()
    {
        _debounce.Dispose();
        Flush();
    }
}
