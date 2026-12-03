using System.Text.Json.Nodes;

namespace PenpotMcp.Tools;

/// <summary>Typed reading of a tool's arguments; a missing or mistyped one throws a message that says what to give.</summary>
public static class Args
{
    public static string Required(JsonObject args, string name)
    {
        var value = Optional(args, name);
        return string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException($"Parameter « {name} » is required: give it and call again.")
            : value;
    }

    public static string? Optional(JsonObject args, string name)
    {
        if (!args.TryGetPropertyValue(name, out var node) || node is null) return null;
        return node is JsonValue v && v.TryGetValue<string>(out var s)
            ? s
            : throw new ArgumentException($"Parameter « {name} » must be text: give it as text and call again.");
    }

    public static double Number(JsonObject args, string name)
    {
        if (args[name] is JsonValue v && v.TryGetValue<double>(out var d)) return d;
        throw new ArgumentException($"Parameter « {name} » is required and must be a number: give it and call again.");
    }

    public static int? OptionalInt(JsonObject args, string name)
    {
        if (!args.TryGetPropertyValue(name, out var node) || node is null) return null;
        if (node is JsonValue v && v.TryGetValue<double>(out var d) && d == Math.Floor(d)) return (int)d;
        throw new ArgumentException($"Parameter « {name} » must be a whole number: give one and call again.");
    }

    public static double? OptionalNumber(JsonObject args, string name)
    {
        if (!args.TryGetPropertyValue(name, out var node) || node is null) return null;
        if (node is JsonValue v && v.TryGetValue<double>(out var d)) return d;
        throw new ArgumentException($"Parameter « {name} » must be a number: give one and call again.");
    }
}
