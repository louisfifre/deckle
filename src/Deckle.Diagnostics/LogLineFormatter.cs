using System.Collections.Frozen;
using System.Globalization;
using System.Text;

namespace Deckle.Diagnostics;

public static class LogLineFormatter
{
    private const string ProviderPrefix = "Deckle-";

    private static readonly FrozenDictionary<string, string> DisplayNames =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["Deckle"] = "App",
            ["Deckle-App"] = "App",
            ["Deckle-Whisp"] = "Dictation",
            ["Deckle-Llm"] = "LLM",
            ["Deckle-Vad"] = "VAD",
            ["Deckle-AnytypeMcp"] = "Anytype MCP",
            ["Deckle-SettingsUx"] = "Settings UX",
            ["Deckle-HotLoop"] = "Loops",
        }.ToFrozenDictionary(StringComparer.Ordinal);

    public static LogLineParts GetParts(EventEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return new LogLineParts(
            entry.Timestamp.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture),
            DisplayName(entry.Provider),
            WithValues(entry, Normalize(entry.FormattedMessage ?? entry.EventName)));
    }

    private static string WithValues(EventEntry entry, string message)
    {
        if (entry.Level != System.Diagnostics.Tracing.EventLevel.Informational
            || entry.MessageShowsValues
            || entry.Payload.Count == 0)
            return message;

        var builder = new StringBuilder(message);
        foreach ((string name, object? value) in entry.Payload)
        {
            string text = Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
            builder.Append(" | ").Append(name).Append('=')
                   .Append(text.ReplaceLineEndings(" "));
        }
        return builder.ToString();
    }

    private static string Normalize(string message)
        => message.Contains('\r') ? message.ReplaceLineEndings("\n") : message;

    public static string Format(EventEntry entry) => GetParts(entry).Text;

    public static string DisplayName(string providerName)
    {
        ArgumentNullException.ThrowIfNull(providerName);

        if (DisplayNames.TryGetValue(providerName, out string? name))
            return name;

        if (!providerName.StartsWith(ProviderPrefix, StringComparison.Ordinal)
            || providerName.Length == ProviderPrefix.Length)
            return providerName;

        ReadOnlySpan<char> suffix = providerName.AsSpan(ProviderPrefix.Length);
        var builder = new StringBuilder(suffix.Length + 4);
        for (int i = 0; i < suffix.Length; i++)
        {
            char c = suffix[i];
            if (c is '.' or '-' or '_')
            {
                if (builder.Length > 0 && builder[builder.Length - 1] != ' ') builder.Append(' ');
                continue;
            }
            if (i > 0 && char.IsUpper(c) && char.IsLower(suffix[i - 1]))
                builder.Append(' ');
            builder.Append(c);
        }
        return builder.ToString().TrimEnd();
    }

    public static string MapSource(string providerName)
    {
        if (string.Equals(providerName, "Deckle", StringComparison.Ordinal))
            return "APP";

        if (providerName.StartsWith(ProviderPrefix, StringComparison.Ordinal))
        {
            string suffix = providerName.Substring(ProviderPrefix.Length);
            if (string.Equals(suffix, "App", StringComparison.Ordinal))
                return "APP";
            return suffix.ToUpperInvariant();
        }

        return providerName.ToUpperInvariant();
    }
}

public readonly record struct LogLineParts(
    string Timestamp,
    string Source,
    string Message)
{
    public string Text
    {
        get
        {
            string prefix = string.Concat(Timestamp, " [", Source, "] ");
            if (!Message.Contains('\n'))
                return prefix + Message;
            return prefix + Message.Replace("\n", "\n" + new string(' ', prefix.Length), StringComparison.Ordinal);
        }
    }
}
