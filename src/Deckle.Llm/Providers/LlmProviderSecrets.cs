namespace Deckle.Llm;

public static class LlmProviderSecrets
{
    public static string ApiKeyName(string providerId) => $"llm-provider-{providerId}-api-key";
}
