using System.Globalization;
using System.Text.Json;

namespace Deckle.Mail.Sorting.Extraction;

/// <summary>Whether a mail asks something of the owner, as the model answers.</summary>
public enum Asking
{
    Yes,
    No,
    Unsure,
}

/// <summary>A deadline as the model states it, with the words of the text that state it.</summary>
public sealed record FactDeadline(DateOnly Date, TimeOnly? Time, string Quote);

/// <summary>The typed facts the model returns for one mail; rules turn them into the core's judgment.</summary>
public sealed record MailFacts
{
    public required Asking Asks { get; init; }
    public bool ChangesSomething { get; init; }
    public SetAsideReason? SetAsideReason { get; init; }
    public required string Title { get; init; }
    public FactDeadline? Deadline { get; init; }
    public IReadOnlyList<string> MatterNumbers { get; init; } = [];

    /// <exception cref="FormatException">The reply holds no usable facts.</exception>
    public static MailFacts Parse(string reply)
    {
        ArgumentNullException.ThrowIfNull(reply);

        // Models wrap the object in code fences or add a sentence around it, and
        // sometimes answer, notice a mistake, and answer again: the last complete
        // object is the one they settled on.
        JsonDocument? document = null;
        string? error = null;
        foreach (var candidate in TopLevelObjects(reply))
        {
            try
            {
                var parsed = JsonDocument.Parse(candidate, new JsonDocumentOptions { AllowTrailingCommas = true });
                document?.Dispose();
                document = parsed;
            }
            catch (JsonException exception)
            {
                error = exception.Message;
            }
        }

        if (document is null)
        {
            throw new FormatException(error is null ? "the reply holds no JSON object" : "the reply is not valid JSON: " + error);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new FormatException("the reply holds no JSON object");
            }

            var asks = ParseAsks(Find(root, "asks"));
            var title = Find(root, "title") is { ValueKind: JsonValueKind.String } t ? t.GetString()!.Trim() : "";
            if (title.Length == 0)
            {
                throw new FormatException("the title is missing");
            }

            return new MailFacts
            {
                Asks = asks,
                ChangesSomething = Find(root, "changes_something") is { ValueKind: JsonValueKind.True },
                SetAsideReason = ParseReason(Find(root, "set_aside_reason")),
                Title = title,
                Deadline = ParseDeadline(Find(root, "deadline")),
                MatterNumbers = ParseNumbers(Find(root, "matter_numbers")),
            };
        }
    }

    // Each balanced {...} run outside JSON strings, in order.
    private static IEnumerable<string> TopLevelObjects(string reply)
    {
        var depth = 0;
        var start = -1;
        var inString = false;
        for (var i = 0; i < reply.Length; i++)
        {
            var c = reply[i];
            if (inString)
            {
                if (c == '\\')
                {
                    i++;
                }
                else if (c == '"')
                {
                    inString = false;
                }
            }
            else if (c == '"' && depth > 0)
            {
                inString = true;
            }
            else if (c == '{')
            {
                if (depth++ == 0)
                {
                    start = i;
                }
            }
            else if (c == '}' && depth > 0 && --depth == 0)
            {
                yield return reply[start..(i + 1)];
            }
        }
    }

    private static JsonElement? Find(JsonElement root, string name)
    {
        foreach (var property in root.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return property.Value;
            }
        }

        return null;
    }

    private static Asking ParseAsks(JsonElement? element) =>
        element switch
        {
            { ValueKind: JsonValueKind.String } e => e.GetString()!.Trim().ToLowerInvariant() switch
            {
                "yes" => Asking.Yes,
                "no" => Asking.No,
                "unsure" => Asking.Unsure,
                var other => throw new FormatException($"asks \"{other}\" is not yes, no or unsure"),
            },
            { ValueKind: JsonValueKind.True } => Asking.Yes,
            { ValueKind: JsonValueKind.False } => Asking.No,
            _ => throw new FormatException("asks is missing"),
        };

    private static SetAsideReason? ParseReason(JsonElement? element)
    {
        if (element is not { ValueKind: JsonValueKind.String } e)
        {
            return null;
        }

        var text = e.GetString()!.Trim();
        if (text.Length == 0 || text.Equals("null", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var key = text.Replace("_", "").Replace("-", "").Replace(" ", "");
        foreach (var reason in Enum.GetValues<SetAsideReason>())
        {
            if (string.Equals(reason.ToString(), key, StringComparison.OrdinalIgnoreCase))
            {
                return reason;
            }
        }

        throw new FormatException($"set_aside_reason \"{text}\" is unknown");
    }

    private static FactDeadline? ParseDeadline(JsonElement? element)
    {
        if (element is not { ValueKind: JsonValueKind.Object } e)
        {
            return null;
        }

        var dateText = Find(e, "date") is { ValueKind: JsonValueKind.String } d ? d.GetString() : null;
        if (dateText is null || dateText.Equals("null", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (!DateOnly.TryParseExact(dateText.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            throw new FormatException($"the deadline date \"{dateText}\" is not YYYY-MM-DD");
        }

        TimeOnly? time = null;
        if (Find(e, "time") is { ValueKind: JsonValueKind.String } t
            && !string.IsNullOrWhiteSpace(t.GetString())
            && !t.GetString()!.Trim().Equals("null", StringComparison.OrdinalIgnoreCase))
        {
            if (!TimeOnly.TryParseExact(t.GetString()!.Trim(), ["HH:mm", "H:mm", "HH:mm:ss"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            {
                throw new FormatException($"the deadline time \"{t.GetString()}\" is not HH:mm");
            }

            time = parsed;
        }

        var quote = Find(e, "quote") is { ValueKind: JsonValueKind.String } q ? q.GetString()! : "";
        return new FactDeadline(date, time, quote);
    }

    private static IReadOnlyList<string> ParseNumbers(JsonElement? element)
    {
        if (element is not { ValueKind: JsonValueKind.Array } array)
        {
            return [];
        }

        return array.EnumerateArray()
            .Where(item => item.ValueKind == JsonValueKind.String)
            .Select(item => item.GetString()!.Trim())
            .Where(number => number.Length > 0)
            .ToList();
    }
}
