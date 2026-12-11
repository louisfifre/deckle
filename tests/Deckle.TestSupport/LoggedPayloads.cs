using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.TestSupport;

public static class LoggedPayloads
{
    public static readonly IReadOnlyList<string> AppNameFields =
    [
        "process",
        "process_name",
        "display_name",
        "foreground_descriptor",
        "app_name",
        "exe_name",
    ];

    public static bool Travels(ProviderManifest.DeclaredEvent declared)
        => declared.Level <= EventLevel.Warning || ObservationTags.IsMilestone(declared.Tags);

    public static IReadOnlyList<(string Payload, ProviderManifest.DeclaredEvent Event)> Carrying(
        Type sourceType, IEnumerable<string> fields)
    {
        string[] wanted = [.. fields];
        var found = new List<(string, ProviderManifest.DeclaredEvent)>();
        foreach (ProviderManifest.DeclaredEvent declared in ProviderManifest.EventsOf(sourceType))
        {
            System.Reflection.MethodInfo method = sourceType.GetMethod(declared.Name)!;
            foreach (System.Reflection.ParameterInfo parameter in method.GetParameters())
            {
                if (wanted.Contains(parameter.Name, StringComparer.Ordinal))
                    found.Add(($"{declared.Name}.{parameter.Name}", declared));
            }
        }
        return found;
    }

    public static IReadOnlyList<string> AppNamesInTheLog(Type sourceType)
        => [.. Carrying(sourceType, AppNameFields)
            .Where(c => Travels(c.Event))
            .Select(c => c.Payload)];
}
