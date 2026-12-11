using System.Text.Json;

namespace Deckle.Shell.Taskbar;

internal abstract record NativeMessage
{
    public static NativeMessage Parse(string line)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(line);
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return new NativeUnreadableMessage(line);

            return Text(root, "t") switch
            {
                "hello" => new NativeHello(
                    Protocol: Number(root, "protocol"),
                    ProcessId: Number(root, "pid"),
                    ModulePath: Text(root, "module")),
                "log" => new NativeLogRecord(
                    Level: NativeLogLevelNames.Parse(Text(root, "level")),
                    Event: Text(root, "event"),
                    Message: Text(root, "msg"),
                    Fields: Fields(root)),
                "status" => new NativeStatus(
                    Generation: Number(root, "generation"),
                    Settled: Text(root, "settled") == "true",
                    Rules: States(root, "rules"),
                    Behaviors: States(root, "behaviors"),
                    Problems: Strings(root, "problems")),
                "tree" => new NativeTreeDump(Tid: Number(root, "tid"), Text: Text(root, "text")),
                "tree_end" => new NativeTreeEnd(Roots: Number(root, "roots")),
                _ => new NativeUnreadableMessage(line),
            };
        }
        catch (JsonException)
        {
            return new NativeUnreadableMessage(line);
        }
    }

    private static string Text(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? ""
            : "";

    private static int Number(JsonElement parent, string name) =>
        int.TryParse(Text(parent, name), out int number) ? number : 0;

    private static IReadOnlyList<NativeRuleState> States(JsonElement parent, string name)
    {
        var states = new List<NativeRuleState>();
        if (parent.TryGetProperty(name, out JsonElement array) && array.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement entry in array.EnumerateArray())
            {
                if (entry.ValueKind != JsonValueKind.Object) continue;
                states.Add(new NativeRuleState(
                    Id: Text(entry, "id"),
                    State: Text(entry, "state"),
                    Matched: Number(entry, "matched"),
                    Active: Number(entry, "active"),
                    Reasserted: Number(entry, "reasserted"),
                    Contested: Number(entry, "contested"),
                    Error: Text(entry, "error")));
            }
        }
        return states;
    }

    private static IReadOnlyList<string> Strings(JsonElement parent, string name)
    {
        var strings = new List<string>();
        if (parent.TryGetProperty(name, out JsonElement array) && array.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement entry in array.EnumerateArray())
            {
                if (entry.ValueKind == JsonValueKind.String) strings.Add(entry.GetString() ?? "");
            }
        }
        return strings;
    }

    private static IReadOnlyDictionary<string, string> Fields(JsonElement parent)
    {
        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        if (parent.TryGetProperty("fields", out JsonElement object_) && object_.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonProperty property in object_.EnumerateObject())
                fields[property.Name] = property.Value.ValueKind == JsonValueKind.String
                    ? property.Value.GetString() ?? ""
                    : property.Value.GetRawText();
        }
        return fields;
    }
}

internal sealed record NativeHello(int Protocol, int ProcessId, string ModulePath) : NativeMessage;

internal sealed record NativeRuleState(
    string Id, string State, int Matched, int Active, int Reasserted, int Contested, string Error);

internal sealed record NativeStatus(
    int Generation,
    bool Settled,
    IReadOnlyList<NativeRuleState> Rules,
    IReadOnlyList<NativeRuleState> Behaviors,
    IReadOnlyList<string> Problems) : NativeMessage;

internal sealed record NativeTreeDump(int Tid, string Text) : NativeMessage;

internal sealed record NativeTreeEnd(int Roots) : NativeMessage;

internal sealed record NativeUnreadableMessage(string Line) : NativeMessage;

internal enum NativeLogLevel
{
    Verbose,
    Info,
    Warning,
    Error,
}

internal static class NativeLogLevelNames
{
    public static NativeLogLevel Parse(string name) => name switch
    {
        "verbose" => NativeLogLevel.Verbose,
        "warning" => NativeLogLevel.Warning,
        "error" => NativeLogLevel.Error,
        _ => NativeLogLevel.Info,
    };
}

internal sealed record NativeLogRecord(
    NativeLogLevel Level,
    string Event,
    string Message,
    IReadOnlyDictionary<string, string> Fields) : NativeMessage
{
    public string FieldsText() =>
        string.Join(" | ", Fields.Select(pair => $"{pair.Key}={pair.Value}"));
}
