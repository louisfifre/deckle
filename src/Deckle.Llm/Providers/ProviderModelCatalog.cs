using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Models;
using Deckle.Diagnostics;

namespace Deckle.Llm;

public readonly record struct ProviderListing(IReadOnlyList<string> Names, Exception? Failure)
{
    public static readonly ProviderListing Empty = new(Array.Empty<string>(), null);
}

public static class ProviderModelCatalog
{
    static readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(10) };

    public static async Task<ProviderListing> ListAsync(
        LlmProvider provider, string? apiKey, CancellationToken cancellationToken)
    {
        try
        {
            IReadOnlyList<string> names = provider.Kind switch
            {
                LlmProviderKind.Ollama           => await OllamaAsync(provider.Endpoint, cancellationToken),
                LlmProviderKind.OpenAiCompatible => await ChatCompletionsAsync(provider.Endpoint, apiKey, cancellationToken),
                LlmProviderKind.Claude           => await ClaudeAsync(apiKey, cancellationToken),
                _ => Array.Empty<string>(),
            };
            return new ProviderListing(names, null);
        }
        catch (Exception ex)
        {
            DeckleLlmSource.Log.ProviderListModelsFailed(provider.Name, ExceptionTypeName.Of(ex), ex.Message);
            return new ProviderListing(Array.Empty<string>(), ex);
        }
    }

    static async Task<IReadOnlyList<string>> OllamaAsync(string endpoint, CancellationToken ct)
    {
        var models = await new OllamaService(() => endpoint).ListModelsAsync(ct);
        var names = new List<string>(models.Count);
        foreach (var m in models) names.Add(m.Name);
        return names;
    }

    static async Task<IReadOnlyList<string>> ChatCompletionsAsync(string endpoint, string? apiKey, CancellationToken ct)
    {
        string url = OpenAiCompatibleEngine.NormalizeUrl(endpoint, "models");
        if (url.Length == 0) return Array.Empty<string>();

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (!string.IsNullOrEmpty(apiKey))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        using var response = await _http.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
        string json = await response.Content.ReadAsStringAsync(ct);
        using var doc = JsonDocument.Parse(json);

        var names = new List<string>();
        if (doc.RootElement.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in data.EnumerateArray())
            {
                if (item.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String)
                    names.Add(id.GetString()!);
            }
        }
        names.Sort(StringComparer.OrdinalIgnoreCase);
        return names;
    }

    static async Task<IReadOnlyList<string>> ClaudeAsync(string? apiKey, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(apiKey)) return Array.Empty<string>();

        var client = new AnthropicClient { ApiKey = apiKey };
        try
        {
            var page = await client.Models.List(new ModelListParams(), ct);
            var names = new List<string>();
            foreach (var m in page.Items) names.Add(m.ID);
            return names;
        }
        catch (AnthropicApiException ex)
        {
            throw new HttpRequestException(ex.Message, inner: ex, statusCode: ex.StatusCode);
        }
    }
}
