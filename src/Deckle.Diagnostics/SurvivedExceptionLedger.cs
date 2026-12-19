using System.Collections.Concurrent;
using System.Reflection;
using System.Text;

namespace Deckle.Diagnostics;

public static class SurvivedExceptionOrigin
{
    public const string UiThread = "ui_thread";

    public const string UnobservedTask = "unobserved_task";
}

public readonly record struct SurvivedException(
    string Origin,
    string Type,
    string Site,
    string Message,
    int Occurrences)
{
    public bool OpensIncident => Occurrences == 1;
}

public sealed class SurvivedExceptionLedger
{
    internal const int MaxMessageLength = 300;

    private readonly ConcurrentDictionary<string, int> _occurrences = new(StringComparer.Ordinal);

    public SurvivedException Note(string origin, Exception exception)
    {
        ArgumentException.ThrowIfNullOrEmpty(origin);
        ArgumentNullException.ThrowIfNull(exception);

        string type = ExceptionTypeName.Of(exception);
        string site = SiteOf(exception);
        int occurrences = _occurrences.AddOrUpdate(
            origin + "|" + type + "|" + site,
            static _ => 1,
            static (_, seen) => seen + 1);
        return new SurvivedException(origin, type, site, OneLine(exception.Message), occurrences);
    }

    internal static string SiteOf(Exception exception)
    {
        MethodBase? method = exception.TargetSite;
        if (method is null) return "(unknown)";

        Type? type = method.DeclaringType;
        string name = AuthoredName(type?.Name) ?? AuthoredName(method.Name) ?? method.Name;
        while (type is not null && type.Name.StartsWith('<'))
            type = type.DeclaringType;

        return type is null ? name : type.Name + "." + name;
    }

    private static string? AuthoredName(string? generated)
    {
        if (generated is null || generated.Length < 3 || generated[0] != '<') return null;
        int end = generated.IndexOf('>');
        return end > 1 ? generated[1..end] : null;
    }

    internal static string OneLine(string message)
    {
        var line = new StringBuilder(Math.Min(message.Length, MaxMessageLength + 3));
        bool pendingSpace = false;
        foreach (char c in message)
        {
            if (char.IsWhiteSpace(c) || char.IsControl(c))
            {
                pendingSpace = line.Length > 0;
                continue;
            }

            if (pendingSpace)
            {
                line.Append(' ');
                pendingSpace = false;
            }

            if (line.Length >= MaxMessageLength)
            {
                line.Append("...");
                break;
            }

            line.Append(c);
        }

        return line.ToString();
    }
}
