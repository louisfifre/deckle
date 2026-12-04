using System.Text.Json;
using Deckle.Mail.Sorting.Extraction;
using Xunit;

namespace Deckle.Mail.Sorting.Tests;

[Trait("Category", "unit")]
public class SortingPromptSchemaTests
{
    [Fact]
    public void TheSchemaRequiresEveryPropertyItDeclaresAndAllowsNoOther()
    {
        using var schema = JsonDocument.Parse(SortingPrompt.ResponseSchema);
        var root = schema.RootElement;

        var properties = root.GetProperty("properties").EnumerateObject().Select(p => p.Name).Order().ToList();
        var required = root.GetProperty("required").EnumerateArray().Select(e => e.GetString()!).Order().ToList();

        Assert.Equal("object", root.GetProperty("type").GetString());
        Assert.Equal(properties, required);
        Assert.False(root.GetProperty("additionalProperties").GetBoolean());
    }

    // The Claude API answered 400 to every mail on 4 December 2026: "Enum value
    // 'newsletter' does not match declared type ['string', 'null']".
    [Fact]
    public void EveryEnumSitsUnderOneTypeThatEachOfItsValuesHas()
    {
        using var schema = JsonDocument.Parse(SortingPrompt.ResponseSchema);

        foreach (var node in Nodes(schema.RootElement).Where(n => n.ValueKind == JsonValueKind.Object && n.TryGetProperty("enum", out _)))
        {
            var type = node.GetProperty("type");
            Assert.Equal(JsonValueKind.String, type.ValueKind);
            var kind = type.GetString() == "string" ? JsonValueKind.String : JsonValueKind.Undefined;
            Assert.All(node.GetProperty("enum").EnumerateArray(), value => Assert.Equal(kind, value.ValueKind));
        }
    }

    private static IEnumerable<JsonElement> Nodes(JsonElement element)
    {
        yield return element;
        IEnumerable<JsonElement> children = element.ValueKind switch
        {
            JsonValueKind.Object => element.EnumerateObject().Select(p => p.Value),
            JsonValueKind.Array => element.EnumerateArray(),
            _ => [],
        };
        foreach (var child in children.SelectMany(Nodes))
        {
            yield return child;
        }
    }

    [Fact]
    public void EveryExampleReplyOfThePromptUsesOnlyTheSchemasProperties()
    {
        using var schema = JsonDocument.Parse(SortingPrompt.ResponseSchema);
        var names = schema.RootElement.GetProperty("properties").EnumerateObject().Select(p => p.Name).Order().ToList();

        var examples = SortingPrompt.System.Split('\n').Select(l => l.Trim()).Where(l => l.StartsWith("{\"asks\"", StringComparison.Ordinal)).ToList();

        // The shape line and the three examples all start that way.
        Assert.True(examples.Count >= 3);
        foreach (var line in examples.Skip(1))
        {
            using var example = JsonDocument.Parse(line);
            Assert.Equal(names, example.RootElement.EnumerateObject().Select(p => p.Name).Order().ToList());
        }
    }
}
