using System.Net.Http.Json;
using Deckle.Diagnostics;

namespace Deckle.Lighting;

public static class HueDiscovery
{
    private const string CloudDiscoveryUrl = "https://discovery.meethue.com/";

    private static readonly HttpClient _http = new()
    {
        Timeout = TimeSpan.FromSeconds(10),
    };

    public static Task<IReadOnlyList<HueBridge>> DiscoverLocalAsync(CancellationToken ct = default)
        => HueLocalDiscovery.DiscoverAsync(ct);

    public static async Task<IReadOnlyList<HueBridge>> DiscoverViaCloudAsync(CancellationToken ct = default)
    {
        DeckleLightingSource.Log.DiscoveryStarted();
        DeckleLightingSource.Log.DiscoveryStartedDetail(CloudDiscoveryUrl);

        try
        {
            var bridges = await _http.GetFromJsonAsync<HueBridge[]>(CloudDiscoveryUrl, ct)
                          ?? [];

            DeckleLightingSource.Log.DiscoveryFound();
            DeckleLightingSource.Log.DiscoveryFoundDetail(bridges.Length);
            foreach (var bridge in bridges)
            {
                DeckleLightingSource.Log.DiscoveryBridgeFound(
                    bridge.Id,
                    bridge.InternalIpAddress);
            }
            return bridges;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            DeckleLightingSource.Log.DiscoveryFailed(ExceptionTypeName.Of(ex), ex.Message);
            return [];
        }
    }
}
