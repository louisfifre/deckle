using System.Diagnostics.Tracing;
using System.Reflection;
using Deckle.Browser.Views;
using Xunit;

namespace Deckle.Browser.App.Tests;

[Trait("Category", "observability")]
public sealed class BrowserLoggingGuardTests
{
    private static readonly string[] Forbidden = ["url", "uri", "title", "host", "domain"];

    private static readonly Assembly[] BrowserAssemblies =
    [
        typeof(Deckle.Browser.BrowserSession).Assembly,
        typeof(DeckleBrowserViewsSource).Assembly,
        typeof(DeckleBrowserAppSource).Assembly,
    ];

    [Fact]
    public void TheGuardSeesTheBrowserProviders()
    {
        Assert.NotEmpty(EventMethods());
    }

    [Fact]
    public void NoEventParameterOfTheBrowserAssembliesNamesAnAddressATitleAHostOrADomain()
    {
        string[] offenders =
        [
            .. EventMethods()
                .SelectMany(m => m.GetParameters().Select(p => (Method: m, Parameter: p)))
                .Where(x => Forbidden.Any(word => x.Parameter.Name!.Contains(word, StringComparison.OrdinalIgnoreCase)))
                .Select(x => $"{x.Method.DeclaringType!.Name}.{x.Method.Name}({x.Parameter.Name})"),
        ];

        Assert.Empty(offenders);
    }

    [Fact]
    public void TheGestureNavigationAndSummaryEventsCarryKindsAndNumbersOnly()
    {
        string[] names = ["GestureStarted", "GestureEnded", "NavigationStarted", "NavigationEnded", "ActivitySummary"];
        string[] allowedWords = ["gesture_kind", "outcome", "web_error", "work_id"];

        MethodInfo[] events = [.. EventMethods().Where(m => names.Contains(m.Name))];
        Assert.Equal(names.Length, events.Length);

        string[] strangers =
        [
            .. events
                .SelectMany(m => m.GetParameters().Select(p => (Method: m, Parameter: p)))
                .Where(x => x.Parameter.ParameterType == typeof(string) && !allowedWords.Contains(x.Parameter.Name!))
                .Select(x => $"{x.Method.Name}({x.Parameter.Name})"),
        ];
        Assert.Empty(strangers);

        foreach (string name in new[] { "GestureStarted", "GestureEnded", "NavigationStarted", "NavigationEnded" })
            Assert.Contains(events.Single(m => m.Name == name).GetParameters(), p => p.Name == "work_id");
        foreach (string name in new[] { "GestureEnded", "NavigationEnded" })
            Assert.Contains(events.Single(m => m.Name == name).GetParameters(), p => p.Name == "duration_ms");
    }

    private static IEnumerable<MethodInfo> EventMethods() =>
        BrowserAssemblies
            .SelectMany(a => a.GetTypes())
            .Where(t => typeof(EventSource).IsAssignableFrom(t))
            .SelectMany(t => t.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            .Where(m => m.GetCustomAttribute<EventAttribute>() is not null);
}
