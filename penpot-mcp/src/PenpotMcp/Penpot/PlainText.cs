using System.Text.Json.Nodes;

namespace PenpotMcp.Penpot;

/// <summary>
/// The person writes the simple dash: nothing this server writes into Penpot carries a long one (em
/// dash, en dash, figure dash, horizontal bar). Names are compared the same way, so a name typed
/// with a long dash still finds the page written with a simple one.
/// </summary>
public static class PlainText
{
    public static string Of(string text) =>
        text.Replace('\u2014', '-').Replace('\u2013', '-').Replace('\u2012', '-').Replace('\u2015', '-');

    public static bool Same(string? a, string? b) =>
        string.Equals(a is null ? null : Of(a), b is null ? null : Of(b), StringComparison.OrdinalIgnoreCase);

    /// <summary>Every string value of the tree, keys left alone, passed through Of; the tree is changed in place.</summary>
    public static JsonNode? Within(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var key in obj.Select(kv => kv.Key).ToList())
                    if (Plain(obj[key]) is { } plain) obj[key] = plain;
                    else Within(obj[key]);
                break;
            case JsonArray array:
                for (var i = 0; i < array.Count; i++)
                    if (Plain(array[i]) is { } plain) array[i] = plain;
                    else Within(array[i]);
                break;
        }
        return node;
    }

    /// <summary>The plain copy of a string value that carries a long dash; null for anything else.</summary>
    private static JsonValue? Plain(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<string>(out var s) && Of(s) is var plain && plain != s
            ? JsonValue.Create(plain)
            : null;
}
