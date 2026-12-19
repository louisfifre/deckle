using System.Collections.Concurrent;
using Deckle.Diagnostics;

namespace Deckle.Orchestration;

public sealed class ExecutableIconCache
{
    public static ExecutableIconCache Shared { get; } = new();

    private readonly Func<string, ExecutableIcon?> _read;
    private readonly ConcurrentDictionary<string, Task<ExecutableIcon?>> _icons =
        new(StringComparer.OrdinalIgnoreCase);

    public ExecutableIconCache() : this(path => ExecutableIconReader.TryRead(path)) { }

    internal ExecutableIconCache(Func<string, ExecutableIcon?> read) => _read = read;

    public async Task<ExecutableIcon?> GetAsync(string path, CancellationToken cancellationToken)
    {
        Task<ExecutableIcon?> read = _icons.GetOrAdd(path, key => Task.Run(() => Read(key)));
        ExecutableIcon? icon = await read.WaitAsync(cancellationToken).ConfigureAwait(true);

        if (icon is null && read.IsCompletedSuccessfully && !_failed.ContainsKey(path))
            _icons.TryRemove(new KeyValuePair<string, Task<ExecutableIcon?>>(path, read));
        return icon;
    }

    private readonly ConcurrentDictionary<string, byte> _failed = new(StringComparer.OrdinalIgnoreCase);

    private ExecutableIcon? Read(string path)
    {
        try
        {
            return _read(path);
        }
        catch (Exception ex)
        {
            _failed[path] = 0;
            DeckleOrchestrationSource.Log.IconReadFailed(
                Path.GetFileName(path), ExceptionTypeName.Of(ex), ex.HResult);
            return null;
        }
    }
}
