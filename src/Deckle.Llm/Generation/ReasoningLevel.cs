using System.Text.Json.Serialization;

namespace Deckle.Llm;

[JsonConverter(typeof(JsonStringEnumConverter<ReasoningLevel>))]
public enum ReasoningLevel
{
    Off,
    Low,
    Medium,
}
