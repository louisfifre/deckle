using System.Text.Json.Serialization;

namespace Deckle.Lighting;

public sealed record HueBridge(
    [property: JsonPropertyName("id")]                string Id,
    [property: JsonPropertyName("internalipaddress")] string InternalIpAddress,
    [property: JsonPropertyName("port")]              int Port);

public sealed record HueCredentials(string Username, string ClientKey)
{
    public string UsernameHead => Username.Length <= 8
        ? Username
        : string.Concat(Username.AsSpan(0, 8), "...");
}
