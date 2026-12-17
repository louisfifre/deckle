using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Deckle.Diagnostics;

namespace Deckle.Llm;

public sealed class OllamaService
{
    static readonly HttpClient _http = new() { Timeout = TimeSpan.FromMinutes(2) };

    readonly Func<string> _getEndpoint;

    public OllamaService(Func<string> getEndpoint)
    {
        _getEndpoint = getEndpoint;
    }

    public async Task<bool> IsAvailableAsync(int maxAttempts = 1, TimeSpan? retryDelay = null)
    {
        if (maxAttempts < 1) maxAttempts = 1;
        TimeSpan delay = retryDelay ?? TimeSpan.FromMilliseconds(500);

        for (int attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
                using var resp = await _http.GetAsync($"{BaseUrl}/api/tags", cts.Token);
                if (resp.IsSuccessStatusCode) return true;
            }
            catch
            {
            }

            if (attempt < maxAttempts)
            {
                try { await Task.Delay(delay); }
                catch { }
            }
        }

        return false;
    }

    public async Task<List<OllamaModel>> ListModelsAsync(CancellationToken ct = default)
    {
        using var resp = await _http.GetAsync($"{BaseUrl}/api/tags", ct);
        resp.EnsureSuccessStatusCode();
        var json = await resp.Content.ReadAsStringAsync(ct);
        try
        {
            var result = JsonSerializer.Deserialize<OllamaTagsResponse>(json, _jsonOpts);
            return result?.Models ?? new();
        }
        catch (JsonException ex)
        {
            string preview = json.Length > 200 ? json[..200] + "..." : json;
            DeckleLlmSource.Log.ListModelsInvalidJson(ExceptionTypeName.Of(ex), ex.Message);
            DeckleLlmSource.Log.ListModelsInvalidJsonDetail(preview);
            return new();
        }
    }

    public async Task<OllamaModelInfo?> ShowModelAsync(string name, CancellationToken ct = default)
    {
        var body = JsonSerializer.Serialize(new OllamaModelRequest { Model = name }, _jsonOpts);
        using var content = new StringContent(body, Encoding.UTF8, "application/json");
        using var resp = await _http.PostAsync($"{BaseUrl}/api/show", content, ct);
        resp.EnsureSuccessStatusCode();
        var json = await resp.Content.ReadAsStringAsync(ct);
        try
        {
            return JsonSerializer.Deserialize<OllamaModelInfo>(json, _jsonOpts);
        }
        catch (JsonException ex)
        {
            string preview = json.Length > 200 ? json[..200] + "..." : json;
            DeckleLlmSource.Log.ShowModelInvalidJson(name, ExceptionTypeName.Of(ex), ex.Message);
            DeckleLlmSource.Log.ShowModelInvalidJsonDetail(preview);
            return null;
        }
    }

    public async Task DeleteModelAsync(string name, CancellationToken ct = default)
    {
        var req = new HttpRequestMessage(HttpMethod.Delete, $"{BaseUrl}/api/delete")
        {
            Content = new StringContent(
                JsonSerializer.Serialize(new OllamaModelRequest { Model = name }, _jsonOpts),
                Encoding.UTF8, "application/json")
        };
        using var resp = await _http.SendAsync(req, ct);
        resp.EnsureSuccessStatusCode();
    }

    static readonly HashSet<string> AllowedSchemes =
        new(StringComparer.OrdinalIgnoreCase) { "http", "https" };

    static string? _lastNonLoopbackHostWarned;

    string BaseUrl
    {
        get
        {
            string endpoint = _getEndpoint();
            if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) || !AllowedSchemes.Contains(uri.Scheme))
                throw new UriFormatException("The Ollama address must be a full http:// or https:// address.");

            string host = uri.Host;
            bool isLoopback =
                uri.IsLoopback ||
                host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
                host == "127.0.0.1" || host == "::1";

            if (!isLoopback && _lastNonLoopbackHostWarned != host)
            {
                DeckleLlmSource.Log.EndpointNonLoopbackHost();
                DeckleLlmSource.Log.EndpointNonLoopbackHostDetail(host);
                _lastNonLoopbackHostWarned = host;
            }

            return $"{uri.Scheme}://{uri.Authority}";
        }
    }

    static readonly JsonSerializerOptions _jsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };
}

public sealed class OllamaModelRequest
{
    public string Model { get; set; } = "";
}

public sealed class OllamaTagsResponse
{
    public List<OllamaModel>? Models { get; set; }
}

public sealed class OllamaModel
{
    public string Name { get; set; } = "";
    public long Size { get; set; }
    public string ModifiedAt { get; set; } = "";
}

public sealed class OllamaModelInfo
{
    public string Modelfile { get; set; } = "";
    public string Template { get; set; } = "";
    public string System { get; set; } = "";
    public Dictionary<string, string>? Parameters { get; set; }
}
