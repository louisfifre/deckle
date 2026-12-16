using System.Net;
using System.Net.Http.Json;
using System.Net.Security;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Deckle.Lighting;

// The Hue bridge serves HTTPS on port 443 with a self-signed certificate rooted on its own private CA.
// Hue CLIP v1 puts the username in the URL path; CLIP v2 uses the hue-application-key header (Entertainment).
public sealed partial class HueBridgeClient : IDisposable, IHueEntertainmentBridgeClient
{
    // Hue caps devicetype at 40 chars; "deckle#" takes 7, leaving 33 for the machine name suffix.
    private const string DeviceTypePrefix = "deckle#";
    private const int    DeviceTypeMaxSuffixLength = 33;

    private readonly HueBridge _bridge;
    private readonly HttpClient _http;
    private HueCredentials? _credentials;
    private bool _disposed;

    public HueBridgeClient(HueBridge bridge)
    {
        ValidateBridge(bridge);
        _bridge = bridge;
        _http = CreateBridgeHttpClient(bridge.InternalIpAddress, bridge.Port);
    }

    internal HueBridgeClient(HueBridge bridge, HttpClient http)
    {
        ValidateBridge(bridge);
        _bridge = bridge;
        _http = http;
    }

    public HueBridgeClient(HueBridge bridge, HueCredentials credentials)
        : this(bridge)
    {
        _credentials = credentials;
    }

    internal HueBridgeClient(HueBridge bridge, HueCredentials credentials, HttpClient http)
        : this(bridge, http)
    {
        _credentials = credentials;
    }

    public HueBridge Bridge => _bridge;

    public HueCredentials? Credentials => _credentials;

    public bool IsPaired => _credentials is not null;

    private static void ValidateBridge(HueBridge bridge)
    {
        if (!IsPrivateBridgeIp(bridge.InternalIpAddress))
        {
            throw new ArgumentException(
                $"Hue bridge IP '{bridge.InternalIpAddress}' is not on a private LAN range " +
                "(RFC1918 or 169.254/16) — the bridge is a local device and any other " +
                "address is rejected to avoid SSRF.",
                nameof(bridge));
        }
    }

    public async Task<IReadOnlyList<HueGroup>> ListGroupsAsync(CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        EnsurePaired();

        DeckleLightingSource.Log.ListingGroups();

        Dictionary<string, HueGroupDto>? dict;
        try
        {
            dict = await _http.GetFromJsonAsync<Dictionary<string, HueGroupDto>>(
                $"api/{_credentials!.Username}/groups", _jsonOptions, ct)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (IsNoAnswer(ex, ct))
        {
            throw new HueBridgeUnreachableException(
                $"Hue bridge at {_bridge.InternalIpAddress} did not answer.", ex);
        }

        if (dict is null)
        {
            DeckleLightingSource.Log.BridgeReturnedNoGroups();
            return [];
        }

        var groups = new List<HueGroup>(dict.Count);
        foreach (var (id, dto) in dict)
        {
            int lightsCount = dto.Lights?.Length ?? 0;
            groups.Add(new HueGroup(id, dto.Name ?? "", dto.Type ?? "Unknown", lightsCount));
        }

        DeckleLightingSource.Log.GroupsListed(_bridge.Id, groups.Count);
        foreach (var g in groups)
        {
            DeckleLightingSource.Log.GroupListed(g.Id, g.Name, g.Type, g.LightsCount);
        }
        return groups;
    }

    private const int AmbientTransitionDeciseconds = 1;

    public Task SetLightColorAsync(string lightId, LightColor color, CancellationToken ct = default)
        => PutStateAsync(
            $"api/{_credentials!.Username}/lights/{lightId}/state",
            color,
            target: $"light_id={lightId}",
            ct);

    private async Task PutStateAsync(string url, LightColor color, string target, CancellationToken ct)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        EnsurePaired();

        var (xy, bri) = HueColorMath.RgbToHueXyBri(color);
        var body = new HueStateRequest
        {
            TransitionTime = AmbientTransitionDeciseconds,
        };

        if (bri == 0)
        {
            body.On = false;
        }
        else
        {
            body.On = true;
            body.Brightness = bri;
            body.Xy = new[] { xy.X, xy.Y };
        }

        var response = await _http.PutAsJsonAsync(url, body, _jsonOptions, ct).ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
        {
            DeckleLightingSource.Log.SetColorFailed(target, (int)response.StatusCode);
            response.EnsureSuccessStatusCode();
        }

        if (bri == 0)
        {
            DeckleLightingSource.Log.PushColorOff(
                target, color.R, color.G, color.B, AmbientTransitionDeciseconds);
        }
        else
        {
            DeckleLightingSource.Log.PushColor(
                target, color.R, color.G, color.B, xy.X, xy.Y, bri, AmbientTransitionDeciseconds);
        }
    }

    public Task IdentifyLightAsync(string lightId, CancellationToken ct = default)
        => SendAlertAsync(lightId, "lselect", "start", ct);

    public Task StopIdentifyAsync(string lightId, CancellationToken ct = default)
        => SendAlertAsync(lightId, "none", "stop", ct);

    private async Task SendAlertAsync(string lightId, string alert, string phase, CancellationToken ct)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        EnsurePaired();

        var body = new HueAlertRequest { Alert = alert };

        var response = await _http.PutAsJsonAsync(
            $"api/{_credentials!.Username}/lights/{lightId}/state",
            body, _jsonOptions, ct).ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
        {
            DeckleLightingSource.Log.IdentifyFailed(phase, lightId, (int)response.StatusCode);
            response.EnsureSuccessStatusCode();
        }

        DeckleLightingSource.Log.LightIdentified(lightId, alert, phase);
    }

    public async Task<IReadOnlyList<HueLight>> ListLightsInGroupAsync(string groupId, CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        EnsurePaired();

        DeckleLightingSource.Log.ListingLightsInGroup();
        DeckleLightingSource.Log.ListingLightsInGroupDetail(groupId);

        var groupDto = await _http.GetFromJsonAsync<HueGroupDto>(
            $"api/{_credentials!.Username}/groups/{groupId}", _jsonOptions, ct)
            .ConfigureAwait(false);

        if (groupDto?.Lights is null || groupDto.Lights.Length == 0)
        {
            DeckleLightingSource.Log.LightsListedEmpty(groupId);
            return [];
        }

        var lightsDict = await _http.GetFromJsonAsync<Dictionary<string, HueLightDto>>(
            $"api/{_credentials!.Username}/lights", _jsonOptions, ct)
            .ConfigureAwait(false);

        if (lightsDict is null)
        {
            DeckleLightingSource.Log.BridgeReturnedNoLights();
            DeckleLightingSource.Log.BridgeReturnedNoLightsDetail(groupId);
            return [];
        }

        var result = new List<HueLight>(groupDto.Lights.Length);
        foreach (var id in groupDto.Lights)
        {
            if (lightsDict.TryGetValue(id, out var dto))
            {
                result.Add(new HueLight(
                    id,
                    dto.Name ?? $"Light {id}",
                    dto.Type ?? "",
                    dto.State?.Reachable ?? true));
            }
            else
            {
                result.Add(new HueLight(id, $"Light {id}", "", false));
            }
        }

        DeckleLightingSource.Log.LightsListed(groupId, result.Count);
        foreach (var l in result)
        {
            DeckleLightingSource.Log.LightListed(l.Id, l.Name, l.Type, l.Reachable);
        }
        return result;
    }

    private void EnsurePaired()
    {
        if (_credentials is null)
        {
            throw new InvalidOperationException(
                "Bridge is not paired. Call PairAsync first.");
        }
    }

    internal static bool IsNoAnswer(Exception ex, CancellationToken ct)
        => ex switch
        {
            TaskCanceledException => !ct.IsCancellationRequested,
            HttpRequestException { StatusCode: null } => true,
            _ => false,
        };

    public static bool IsPrivateBridgeIp(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return false;
        if (!IPAddress.TryParse(s, out var ip)) return false;
        if (ip.AddressFamily != AddressFamily.InterNetwork) return false;

        var b = ip.GetAddressBytes();
        return
            b[0] == 10
         || (b[0] == 172 && b[1] >= 16 && b[1] <= 31)
         || (b[0] == 192 && b[1] == 168)
         || (b[0] == 169 && b[1] == 254);
    }

    internal static HttpClient CreateBridgeHttpClient(string ip, int port)
    {
        var handler = new SocketsHttpHandler
        {
            SslOptions = new SslClientAuthenticationOptions
            {
                RemoteCertificateValidationCallback = (_, _, _, _) => true,
            },
        };

        return new HttpClient(handler)
        {
            BaseAddress = new Uri($"https://{ip}:{port}/"),
            Timeout = TimeSpan.FromSeconds(10),
        };
    }

    private static string BuildDeviceType(string machineName)
    {
        // Hue rejects spaces and many punctuation characters in the devicetype suffix.
        Span<char> buffer = stackalloc char[DeviceTypeMaxSuffixLength];
        int length = 0;
        foreach (char c in machineName)
        {
            if (length >= buffer.Length) break;
            buffer[length++] = char.IsLetterOrDigit(c) || c == '-' ? c : '-';
        }
        var suffix = length == 0 ? "host" : new string(buffer[..length]);
        return DeviceTypePrefix + suffix;
    }

    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        PropertyNameCaseInsensitive = true,
    };

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _http.Dispose();
    }

}

public sealed class HuePairingException : Exception
{
    public HuePairingException(string message) : base(message) { }
    public HuePairingException(string message, Exception inner) : base(message, inner) { }
}

public sealed class HueBridgeUnreachableException : Exception
{
    public HueBridgeUnreachableException(string message) : base(message) { }
    public HueBridgeUnreachableException(string message, Exception inner) : base(message, inner) { }
}
