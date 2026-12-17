using System.Diagnostics;
using Deckle.Diagnostics;

namespace Deckle.Lighting;

internal sealed class HueLightStateRestorer
{
    internal static readonly TimeSpan DefaultWatchWindow = TimeSpan.FromSeconds(3);
    internal static readonly TimeSpan DefaultPollInterval = TimeSpan.FromMilliseconds(250);

    private static readonly TimeSpan WriteTimeout = TimeSpan.FromSeconds(3);

    private const int MaxRewritesPerLight = 2;

    private readonly IHueLightStateClient _client;
    private readonly TimeSpan _watchWindow;
    private readonly TimeSpan _pollInterval;

    public HueLightStateRestorer(IHueLightStateClient client, TimeSpan watchWindow, TimeSpan pollInterval)
    {
        _client = client;
        _watchWindow = watchWindow;
        _pollInterval = pollInterval;
    }

    public async Task<IReadOnlyDictionary<string, HueLightState>?> CaptureAsync(
        string scopeId,
        IReadOnlyCollection<string> lightIds,
        CancellationToken ct)
    {
        if (lightIds.Count == 0) return null;

        try
        {
            var all = await _client.GetLightStatesAsync(ct).ConfigureAwait(false);
            var states = new Dictionary<string, HueLightState>(lightIds.Count, StringComparer.Ordinal);
            foreach (var id in lightIds)
            {
                if (all.TryGetValue(id, out var state))
                    states[id] = state;
            }
            DeckleLightingSource.Log.EntertainmentLightStatesCapturedDetail(scopeId, states.Count, lightIds.Count);
            return states;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            DeckleLightingSource.Log.EntertainmentLightStatesCaptureFailed(ExceptionTypeName.Of(ex), ex.Message);
            return null;
        }
    }

    public async Task RestoreBestEffortAsync(IReadOnlyDictionary<string, HueLightState>? saved)
    {
        if (saved is null || saved.Count == 0) return;

        long startedAt = Stopwatch.GetTimestamp();
        using var cts = new CancellationTokenSource(_watchWindow + WriteTimeout);
        var rewrites = new Dictionary<string, int>(saved.Count, StringComparer.Ordinal);
        int corrections = 0;
        var failed = new HashSet<string>(StringComparer.Ordinal);

        await WriteStatesAsync(saved.Keys, saved, failed, cts.Token).ConfigureAwait(false);

        try
        {
            while (Stopwatch.GetElapsedTime(startedAt) < _watchWindow)
            {
                await Task.Delay(_pollInterval, cts.Token).ConfigureAwait(false);

                var current = await _client.GetLightStatesAsync(cts.Token).ConfigureAwait(false);
                var drifted = new List<string>();
                foreach (var (id, state) in saved)
                {
                    if (failed.Contains(id)) continue;
                    if (!current.TryGetValue(id, out var now) || state.Matches(now)) continue;
                    int count = rewrites.GetValueOrDefault(id);
                    if (count >= MaxRewritesPerLight) continue;
                    rewrites[id] = count + 1;
                    drifted.Add(id);
                }

                if (drifted.Count == 0) continue;
                corrections += drifted.Count;
                await WriteStatesAsync(drifted, saved, failed, cts.Token).ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            DeckleLightingSource.Log.HueStepFailedDetail("restore_watch", ExceptionTypeName.Of(ex), ex.Message);
        }

        DeckleLightingSource.Log.EntertainmentLightStatesRestored(
            saved.Count - failed.Count,
            corrections,
            failed.Count,
            (long)Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds);
    }

    private async Task WriteStatesAsync(
        IEnumerable<string> lightIds,
        IReadOnlyDictionary<string, HueLightState> saved,
        HashSet<string> failed,
        CancellationToken ct)
    {
        var ids = lightIds.ToArray();
        var writes = new Task[ids.Length];
        for (int i = 0; i < ids.Length; i++)
            writes[i] = _client.SetLightStateAsync(ids[i], saved[ids[i]], ct);

        for (int i = 0; i < ids.Length; i++)
        {
            try
            {
                await writes[i].ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                if (failed.Add(ids[i]))
                    DeckleLightingSource.Log.EntertainmentLightRestoreFailed(ids[i], ExceptionTypeName.Of(ex), ex.Message);
            }
        }
    }
}

internal interface IHueLightStateClient
{
    Task<IReadOnlyDictionary<string, HueLightState>> GetLightStatesAsync(CancellationToken ct = default);
    Task SetLightStateAsync(string lightId, HueLightState state, CancellationToken ct = default);
}
