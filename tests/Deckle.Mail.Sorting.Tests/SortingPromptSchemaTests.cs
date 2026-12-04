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
