using System.Diagnostics.Tracing;
using System.Reflection;
using Xunit;

namespace Deckle.Projects.Tests;

[Trait("Category", "regression")]
public sealed class DeckleProjectsSourceEventIdTests
{
    [Fact]
    public void EveryProjectsEventHasItsOwnId()
    {
        var clashes = typeof(DeckleProjectsSource)
            .GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Select(m => (Method: m.Name, Attribute: m.GetCustomAttribute<EventAttribute>()))
            .Where(e => e.Attribute is not null)
            .GroupBy(e => e.Attribute!.EventId)
            .Where(g => g.Count() > 1)
            .Select(g => $"{g.Key}: {string.Join(", ", g.Select(e => e.Method))}")
            .ToArray();

        Assert.Empty(clashes);
    }

    [Fact]
    public void NoEventPayloadIsNamedAfterAPathAProjectOrAnAction()
    {
        string[] forbidden = ["path", "name", "folder", "project", "action", "label", "script", "url", "remote", "title"];
        var offenders = typeof(DeckleProjectsSource)
            .GetMethods(BindingFlags.Instance | BindingFlags.Public)
            .Where(m => m.GetCustomAttribute<EventAttribute>() is not null)
            .SelectMany(m => m.GetParameters().Select(p => (Method: m.Name, Parameter: p.Name!)))
            .Where(p => forbidden.Contains(p.Parameter, StringComparer.OrdinalIgnoreCase))
            .Select(p => $"{p.Method}({p.Parameter})")
            .ToArray();

        Assert.Empty(offenders);
    }
}
