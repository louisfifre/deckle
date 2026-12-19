using System.Diagnostics.Tracing;
using System.Reflection;
using Xunit;

namespace Deckle.FolderMap.Tests;

[Trait("Category", "regression")]
public sealed class DeckleFolderMapSourceEventIdTests
{
    [Fact]
    public void EveryFolderMapEventHasItsOwnId()
    {
        var clashes = typeof(DeckleFolderMapSource)
            .GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Select(m => (Method: m.Name, Attribute: m.GetCustomAttribute<EventAttribute>()))
            .Where(e => e.Attribute is not null)
            .GroupBy(e => e.Attribute!.EventId)
            .Where(g => g.Count() > 1)
            .Select(g => $"{g.Key}: {string.Join(", ", g.Select(e => e.Method))}")
            .ToArray();

        Assert.Empty(clashes);
    }
}
