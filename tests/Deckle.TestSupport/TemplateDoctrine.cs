using System.Diagnostics.Tracing;
using System.Reflection;
using System.Text.RegularExpressions;
using Deckle.Diagnostics;

namespace Deckle.TestSupport;

public static partial class TemplateDoctrine
{
    public const string ReasonToWrite = "why this template cannot follow the doctrine";

    public static string? Breach(EventLevel level, string? message, int payloadCount)
    {
        if (message is null) return "no Message";

        switch (level)
        {
            case EventLevel.Informational:
                return IsSentence(message) ? null : "an Informational template is a sentence alone";

            case EventLevel.Verbose:
                if (payloadCount == 0) return "a Verbose event without a payload has no pair to show";
                return IsPairs(message) ? null : "a Verbose template is name={n} pairs only";

            default:
                if (payloadCount == 0)
                {
                    return IsSentence(message)
                        ? null
                        : "a Warning or Error template without a payload is a sentence alone";
                }

                int newline = message.IndexOf('\n');
                bool shaped = newline > 0
                    && IsSentence(message[..newline])
                    && IsPairs(message[(newline + 1)..]);
                return shaped ? null : "a Warning or Error template is a sentence, a newline, then name={n} pairs";
        }
    }

    public static IReadOnlyList<string> Violations(
        IEnumerable<Type> sourceTypes, IReadOnlyDictionary<string, string> knownBreaches)
    {
        var failures = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (Type sourceType in sourceTypes)
        {
            foreach (MethodInfo method in sourceType.GetMethods(
                         BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
            {
                EventAttribute? attribute = method.GetCustomAttribute<EventAttribute>();
                if (attribute is null) continue;

                string key = $"{sourceType.Name}.{method.Name}";
                seen.Add(key);
                int payloadCount = method.GetParameters().Length;
                string? breach = Breach(attribute.Level, attribute.Message, payloadCount);
                bool listed = knownBreaches.ContainsKey(key);

                if (breach is not null && !listed)
                    failures.Add($"{{ \"{key}\", \"{ReasonToWrite}\" }}, // {attribute.Level}: {breach}");
                else if (breach is null && listed)
                {
                    failures.Add($"stale: {key} now follows the doctrine, remove it from the list");
                }

                ParameterInfo[] parameters = method.GetParameters();
                foreach (Match pair in LabelPair().Matches(attribute.Message ?? ""))
                {
                    int index = int.Parse(pair.Groups[2].Value);
                    string label = pair.Groups[1].Value;
                    if (index < parameters.Length && parameters[index].Name != label)
                        failures.Add($"label: {key} label '{label}' shows parameter {index} '{parameters[index].Name}'");
                }

                string? widened = WidenedBinding(method);
                if (widened is not null)
                    failures.Add($"binding: {key} {widened}");

                if (attribute.Keywords == 0)
                    failures.Add($"keywords: {key} has no Keywords");

                bool milestone = (attribute.Tags & ObservationTags.Milestone) != 0;
                if (milestone && attribute.Level == EventLevel.Verbose)
                    failures.Add($"level: {key} is a Milestone at Verbose");
                if (method.Name.EndsWith("Detail", StringComparison.Ordinal) && attribute.Level != EventLevel.Verbose)
                    failures.Add($"level: {key} is a Detail at {attribute.Level}, not Verbose");

                if ((attribute.Tags & ObservationTags.Dataset) == 0)
                {
                    foreach (ParameterInfo parameter in parameters.Where(p => p.ParameterType == typeof(string)))
                    {
                        string? token = PayloadExclusion.Excluded(parameter.Name ?? "");
                        if (token is not null)
                            failures.Add($"excluded: {key} parameter '{parameter.Name}' matches '{token}'");
                    }
                }
            }

            failures.AddRange(IdViolations(sourceType));
        }

        foreach (string key in knownBreaches.Keys)
        {
            if (!seen.Contains(key))
                failures.Add($"stale: {key} matches no event, remove it from the list");
        }

        return failures;
    }

    private static IEnumerable<string> IdViolations(Type sourceType)
    {
        var ids = sourceType
            .GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
            .Select(m => (m.Name, Attribute: m.GetCustomAttribute<EventAttribute>()))
            .Where(e => e.Attribute is not null)
            .Select(e => (e.Name, e.Attribute!.EventId))
            .ToList();

        foreach (var group in ids.GroupBy(e => e.EventId).Where(g => g.Count() > 1))
            yield return $"id: {sourceType.Name} events {string.Join(", ", group.Select(e => e.Name))} share id {group.Key}";

        var used = ids.Select(e => e.EventId).ToHashSet();
        foreach (FieldInfo field in sourceType.GetFields(
                     BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
        {
            if (field.IsLiteral && field.FieldType == typeof(int) && field.Name.StartsWith("Evt", StringComparison.Ordinal)
                && !used.Contains((int)field.GetRawConstantValue()!))
                yield return $"dead id: {sourceType.Name}.{field.Name} = {field.GetRawConstantValue()} is the id of no event";
        }
    }

    public static string? WidenedBinding(MethodInfo method)
    {
        Type[] declared = method.GetParameters().Select(p => p.ParameterType).ToArray();
        Type[][] typed = TypedWriteEventOverloads.Value;

        if (typed.Any(o => o.SequenceEqual(declared))) return null;

        Type[]? widened = typed.FirstOrDefault(o =>
            o.Length == declared.Length
            && o.Zip(declared).All(pair => WidensTo(pair.Second, pair.First)));
        if (widened is null) return null;

        return $"({string.Join(", ", declared.Select(t => t.Name))}) binds to WriteEvent's "
             + $"({string.Join(", ", widened.Select(t => t.Name))}) overload; declare those types";
    }

    private static readonly Lazy<Type[][]> TypedWriteEventOverloads = new(() =>
        typeof(EventSource)
            .GetMethods(BindingFlags.Instance | BindingFlags.NonPublic)
            .Where(m => m.Name == "WriteEvent" && (m.IsFamily || m.IsFamilyOrAssembly))
            .Select(m => m.GetParameters())
            .Where(ps => ps.Length >= 1 && ps[0].ParameterType == typeof(int)
                      && !ps.Any(p => p.IsDefined(typeof(ParamArrayAttribute))))
            .Select(ps => ps.Skip(1).Select(p => p.ParameterType).ToArray())
            .ToArray());

    private static bool WidensTo(Type from, Type to)
    {
        if (from == to) return true;
        if (to == typeof(int))
            return from == typeof(sbyte) || from == typeof(byte) || from == typeof(short)
                || from == typeof(ushort) || from == typeof(char);
        if (to == typeof(long))
            return from == typeof(sbyte) || from == typeof(byte) || from == typeof(short)
                || from == typeof(ushort) || from == typeof(char) || from == typeof(int)
                || from == typeof(uint);
        return false;
    }

    private static bool IsSentence(string text)
        => text.Any(char.IsLetter)
            && !text.Contains('|')
            && !text.Contains('\n')
            && !Placeholder().IsMatch(text);

    private static bool IsPairs(string text)
        => text.Split(" | ").All(pair => Pair().IsMatch(pair));

    [GeneratedRegex(@"(?<![A-Za-z0-9_])([a-z][a-z0-9_]*)=[^\s|{]*\{(\d+)")]
    private static partial Regex LabelPair();

    [GeneratedRegex(@"\{\d+")]
    private static partial Regex Placeholder();

    [GeneratedRegex(@"^[a-z][a-z0-9_]*=[^\s|]*\{\d+(,[^}]*)?(:[^}]*)?\}[^\s|]*$")]
    private static partial Regex Pair();
}
