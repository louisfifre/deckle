using System.Text.Json.Serialization;

namespace Deckle.Orchestration;

[JsonConverter(typeof(JsonStringEnumConverter<AppKind>))]
public enum AppKind
{
    App,
    Game,
}
