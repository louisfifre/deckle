namespace Deckle.Llm;

public readonly record struct GenerationRequest(
    string Model,
    string SystemPrompt,
    string UserText,
    string Label,
    double? Temperature = null,
    int? NumCtx = null,
    double? TopP = null,
    double? RepeatPenalty = null,
    string KeepAlive = "5m",
    PromptCacheScope Cache = PromptCacheScope.None,
    ReasoningLevel? Reasoning = null,
    GenerationImage? Image = null,
    string? JsonSchema = null,
    int? MaxOutputTokens = null);

public enum PromptCacheScope
{
    None,

    SystemPrompt,

    WholeRequest,
}
