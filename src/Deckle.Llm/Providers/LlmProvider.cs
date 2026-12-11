namespace Deckle.Llm;

public sealed class LlmProvider
{
    public string Id { get; set; } = "";

    public string Name { get; set; } = "";

    public LlmProviderKind Kind { get; set; } = LlmProviderKind.OpenAiCompatible;

    public string Endpoint { get; set; } = "";

    public bool Enabled { get; set; } = true;
}
