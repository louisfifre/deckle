using System.Diagnostics.Tracing;
using System.Reflection;
using Xunit;

namespace Deckle.Movies.Tests;

[Trait("Category", "unit")]
public sealed class DeckleMoviesSourceEventIdTests
{
    private static readonly BindingFlags Methods = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    [Fact]
    public void EveryMoviesEventHasItsOwnId()
    {
        var clashes = typeof(DeckleMoviesSource)
            .GetMethods(Methods)
            .Select(m => (Method: m.Name, Attribute: m.GetCustomAttribute<EventAttribute>()))
            .Where(e => e.Attribute is not null)
            .GroupBy(e => e.Attribute!.EventId)
            .Where(g => g.Count() > 1)
            .Select(g => $"{g.Key}: {string.Join(", ", g.Select(e => e.Method))}")
            .ToArray();

        Assert.Empty(clashes);
    }

    [Fact]
    public void EveryEventIdConstantIsTheIdOfTheEventItIsNamedFor()
    {
        var mismatches = typeof(DeckleMoviesSource)
            .GetFields(BindingFlags.Static | BindingFlags.Public)
            .Where(f => f.Name.StartsWith("Evt", StringComparison.Ordinal))
            .Select(f => (Name: f.Name[3..], Id: (int)f.GetRawConstantValue()!))
            .Where(c => typeof(DeckleMoviesSource).GetMethod(c.Name)?.GetCustomAttribute<EventAttribute>()?.EventId != c.Id)
            .Select(c => c.Name)
            .ToArray();

        Assert.Empty(mismatches);
    }
}
