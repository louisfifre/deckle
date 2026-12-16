using System.Net.Http.Json;

namespace Deckle.Lighting;

public sealed partial class HueBridgeClient
{
    public async Task<string> GetBridgeIdAsync(CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var config = await _http.GetFromJsonAsync<HueConfigDto>("api/config", _jsonOptions, ct)
            .ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(config?.BridgeId))
        {
            throw new InvalidDataException("Hue bridge configuration did not contain a bridge id.");
        }

        return config.BridgeId.Trim();
    }
}
