using System.Text.Json.Serialization;

namespace Deckle.Llm;

[JsonConverter(typeof(JsonStringEnumConverter<LlmProviderKind>))]
public enum LlmProviderKind
{
    Ollama,
    OpenAiCompatible,
    Claude,
}
