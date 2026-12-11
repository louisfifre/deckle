using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Deckle.Llm;

public sealed class OpenAiCompatibleEngine : IGenerationEngine
{
    static readonly HttpClient _http = new() { Timeout = Timeout.InfiniteTimeSpan };

    static readonly JsonSerializerOptions _jsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly string _endpoint;
    private readonly Func<string?> _apiKey;

    private readonly HttpClient _imageHttp;

    public OpenAiCompatibleEngine(string endpoint, Func<string?> apiKey)
        : this(endpoint, apiKey, ImageRequestTransport.Client) { }

    internal OpenAiCompatibleEngine(string endpoint, Func<string?> apiKey, HttpClient imageHttp)
    {
        _endpoint = endpoint;
        _apiKey = apiKey;
        _imageHttp = imageHttp;
    }

    public GenerationResult Generate(GenerationRequest request, CancellationToken cancellationToken)
    {
        string url = NormalizeChatUrl(_endpoint);
        LocalEndpoint.RequireForImage(request, url);
        var sw = System.Diagnostics.Stopwatch.StartNew();

        DeckleLlmSource.Log.GenerationStartedDetail(
            request.UserText.Length, request.Model, request.Label, "chat-completions", FormatOptions(request));

        var messages = new List<object>(2);
        if (!string.IsNullOrWhiteSpace(request.SystemPrompt))
            messages.Add(new { role = "system", content = request.SystemPrompt });
        messages.Add(new { role = "user", content = UserContent(request) });

        object? responseFormat = request.JsonSchema is { } schema
            ? new
            {
                type = "json_schema",
                json_schema = new { name = "reply", strict = true, schema = JsonDocument.Parse(schema).RootElement.Clone() },
            }
            : null;

        var body = new
        {
            model           = request.Model,
            messages,
            stream          = false,
            temperature     = request.Temperature,
            top_p           = request.TopP,
            response_format = responseFormat,
            max_tokens      = request.MaxOutputTokens,
        };

        string json = JsonSerializer.Serialize(body, _jsonOpts);
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
        string? apiKey = _apiKey();
        if (!string.IsNullOrEmpty(apiKey))
            httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        using var response = (request.Image is null ? _http : _imageHttp)
            .SendAsync(httpRequest, cancellationToken).GetAwaiter().GetResult();
        if (request.Image is not null)
            ImageRequestTransport.ThrowIfFailed(response, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            string error = response.Content.ReadAsStringAsync(cancellationToken).GetAwaiter().GetResult();
            throw new HttpRequestException(
                $"{(int)response.StatusCode} {response.ReasonPhrase}: {Trim(error, 300)}",
                inner: null,
                statusCode: response.StatusCode);
        }

        string responseJson = response.Content.ReadAsStringAsync(cancellationToken).GetAwaiter().GetResult();
        using var doc = JsonDocument.Parse(responseJson);
        var root = doc.RootElement;

        string text = root.TryGetProperty("choices", out var choices)
                      && choices.ValueKind == JsonValueKind.Array
                      && choices.GetArrayLength() > 0
                      && choices[0].TryGetProperty("message", out var message)
                      && message.TryGetProperty("content", out var content)
            ? content.GetString() ?? ""
            : "";

        string finishReason = choices.ValueKind == JsonValueKind.Array
                              && choices.GetArrayLength() > 0
                              && choices[0].TryGetProperty("finish_reason", out var finish)
                              && finish.ValueKind == JsonValueKind.String
            ? finish.GetString() ?? ""
            : "";

        int promptTokens = 0, evalTokens = 0;
        if (root.TryGetProperty("usage", out var usage))
        {
            promptTokens = GetInt(usage, "prompt_tokens");
            evalTokens   = GetInt(usage, "completion_tokens");
        }

        sw.Stop();
        string trimmed = text.Trim();
        DeckleLlmSource.Log.GenerationResponseDetail(
            sw.ElapsedMilliseconds, request.UserText.Length, trimmed.Length, request.Label,
            0, 0, sw.ElapsedMilliseconds, promptTokens, evalTokens, finishReason);

        return new GenerationResult(
            Text:         trimmed,
            TotalMs:      sw.ElapsedMilliseconds,
            LoadMs:       0,
            PromptEvalMs: 0,
            EvalMs:       sw.ElapsedMilliseconds,
            PromptTokens: promptTokens,
            EvalTokens:   evalTokens,
            StoppedForLength: finishReason == "length");
    }

    static object UserContent(GenerationRequest request)
    {
        if (request.Image is null) return request.UserText;
        string dataUri = $"data:{request.Image.MediaType};base64,{request.Image.ToBase64()}";
        return new object[]
        {
            new { type = "text", text = request.UserText },
            new { type = "image_url", image_url = new { url = dataUri } },
        };
    }

    internal static string NormalizeChatUrl(string endpoint) => NormalizeUrl(endpoint, "chat/completions");

    internal static string NormalizeUrl(string endpoint, string path)
    {
        string trimmed = (endpoint ?? "").Trim().TrimEnd('/');
        if (trimmed.Length == 0) return trimmed;
        if (trimmed.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase))
            trimmed = trimmed[..^"/chat/completions".Length];
        if (!trimmed.EndsWith("/v1", StringComparison.OrdinalIgnoreCase))
            trimmed += "/v1";
        return trimmed + "/" + path;
    }

    static string FormatOptions(GenerationRequest request)
    {
        var parts = new List<string>(2);
        if (request.Temperature.HasValue) parts.Add($"temp={request.Temperature.Value}");
        if (request.TopP.HasValue)        parts.Add($"top_p={request.TopP.Value}");
        if (request.MaxOutputTokens.HasValue) parts.Add($"max_out={request.MaxOutputTokens.Value}");
        return parts.Count == 0 ? "defaults" : string.Join(" ", parts);
    }

    static int GetInt(JsonElement element, string name) =>
        element.TryGetProperty(name, out var prop) && prop.ValueKind == JsonValueKind.Number
            ? prop.GetInt32()
            : 0;

    static string Trim(string s, int max) => s.Length <= max ? s : s[..max] + "…";
}
