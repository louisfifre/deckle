using System.Globalization;
using System.Text.Json.Nodes;

namespace Deckle.Anytype;

// Anytype v2 properties: keyed object; select is an array of names, objects an array of ids, checkbox present only when true
public sealed class AnytypeV2PropertyMap(JsonObject? properties)
{
    public static AnytypeV2PropertyMap Of(AnytypeV2ObjectDocument document) => new(document.Properties);

    public string Name => Text("name") ?? "";

    public string? Text(string key)
    {
        string? s = Value(key) is JsonValue v && v.TryGetValue(out string? text) ? text : null;
        return string.IsNullOrEmpty(s) ? null : s;
    }

    public bool Checkbox(string key) =>
        Value(key) is JsonValue v && v.TryGetValue(out bool ticked) && ticked;

    public string? Day(string key)
    {
        string? iso = Text(key);
        return iso is { Length: >= 10 } ? iso[..10] : null;
    }

    public string? Number(string key) =>
        Value(key) is JsonValue v && v.TryGetValue(out double n)
            ? n.ToString(CultureInfo.InvariantCulture)
            : null;

    public IReadOnlyList<string> Names(string key) => Strings(key);

    public string? Select(string key) => Strings(key).FirstOrDefault();

    public IReadOnlyList<string> ObjectIds(string key) => Strings(key);

    public int Count(string key) => Value(key) is JsonArray array ? array.Count : 0;

    public bool InBin => Checkbox("is_archived");

    private JsonNode? Value(string key) => properties is not null && properties.TryGetPropertyValue(key, out JsonNode? n) ? n : null;

    private List<string> Strings(string key)
    {
        var list = new List<string>();
        switch (Value(key))
        {
            case JsonArray array:
                foreach (JsonNode? item in array)
                    if (item is JsonValue v && v.TryGetValue(out string? s) && !string.IsNullOrEmpty(s))
                        list.Add(s);
                break;
            case JsonValue single when single.TryGetValue(out string? one) && !string.IsNullOrEmpty(one):
                list.Add(one);
                break;
        }
        return list;
    }
}
