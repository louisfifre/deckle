using System.Diagnostics.Tracing;
using System.Reflection;
using Deckle.Diagnostics;

namespace Deckle.TestSupport;

public static class ProviderManifest
{
    public const string RecoveredSuffix = "Recovered";

    public sealed record DeclaredEvent(string Name, int Id, EventLevel Level, EventTags Tags);

    public static IReadOnlyList<DeclaredEvent> EventsOf(Type sourceType)
    {
        var events = new List<DeclaredEvent>();
        foreach (MethodInfo method in sourceType.GetMethods(
                     BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
        {
            EventAttribute? attribute = method.GetCustomAttribute<EventAttribute>();
            if (attribute is null) continue;
            events.Add(new DeclaredEvent(method.Name, attribute.EventId, attribute.Level, attribute.Tags));
        }
        return events;
    }

    public static IReadOnlyList<string> PayloadNamesOf(Type sourceType)
    {
        var names = new List<string>();
        foreach (MethodInfo method in sourceType.GetMethods(
                     BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
        {
            if (method.GetCustomAttribute<EventAttribute>() is null) continue;
            foreach (ParameterInfo parameter in method.GetParameters())
                names.Add($"{method.Name}.{parameter.Name}");
        }
        return names;
    }

    public static IReadOnlyList<string> ClosersOutsideTheLog(
        Type sourceType, params string[] otherClosers)
    {
        IReadOnlyList<DeclaredEvent> events = EventsOf(sourceType);
        var missing = new List<string>();

        foreach (DeclaredEvent declared in events)
        {
            bool isCloser = declared.Name.EndsWith(RecoveredSuffix, StringComparison.Ordinal)
                || otherClosers.Contains(declared.Name);
            if (isCloser && !ObservationTags.IsMilestone(declared.Tags))
                missing.Add(declared.Name);
        }

        foreach (string name in otherClosers)
        {
            if (!events.Any(declared => declared.Name == name))
                missing.Add($"{name} (no such event)");
        }

        return missing;
    }
}
