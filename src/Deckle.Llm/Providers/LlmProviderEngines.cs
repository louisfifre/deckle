using Deckle.Security;

namespace Deckle.Llm;

public sealed class LlmProviderEngines : IGenerationEngineResolver
{
    private readonly Func<IReadOnlyList<LlmProvider>> _providers;
    private readonly ISecretVault _vault;
    private readonly object _lock = new();
    private readonly Dictionary<string, (LlmProviderKind Kind, string Endpoint, IGenerationEngine Engine)> _cache = new();

    public LlmProviderEngines(Func<IReadOnlyList<LlmProvider>> providers, ISecretVault vault)
    {
        _providers = providers;
        _vault = vault;
    }

    public static LlmProviderEngines CreateDefault(Func<IReadOnlyList<LlmProvider>> providers) =>
        new(providers, SecretVault.CreateDefault());

    public IGenerationEngine? Resolve(string providerId)
    {
        if (string.IsNullOrWhiteSpace(providerId)) return null;

        LlmProvider? provider = null;
        foreach (var p in _providers())
        {
            if (p.Id == providerId) { provider = p; break; }
        }
        if (provider is null || !provider.Enabled) return null;

        string endpoint = provider.Endpoint?.Trim() ?? "";
        lock (_lock)
        {
            if (_cache.TryGetValue(providerId, out var cached)
                && cached.Kind == provider.Kind
                && cached.Endpoint == endpoint)
            {
                return cached.Engine;
            }

            var engine = Build(provider, endpoint);
            _cache[providerId] = (provider.Kind, endpoint, engine);
            return engine;
        }
    }

    private IGenerationEngine Build(LlmProvider provider, string endpoint)
    {
        string secretName = LlmProviderSecrets.ApiKeyName(provider.Id);
        string? ApiKey() => _vault.TryGet(secretName, out string? key) ? key : null;

        return provider.Kind switch
        {
            LlmProviderKind.Ollama           => new OllamaEngine(endpoint),
            LlmProviderKind.OpenAiCompatible => new OpenAiCompatibleEngine(endpoint, ApiKey),
            LlmProviderKind.Claude           => new ClaudeEngine(ApiKey),
            _ => throw new NotSupportedException($"Provider kind {provider.Kind} has no engine."),
        };
    }
}
