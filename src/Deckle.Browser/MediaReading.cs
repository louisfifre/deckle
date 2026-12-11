using System.Globalization;
using System.Text.Json;

namespace Deckle.Browser;

public sealed record MediaReading(string Title, string Artist, double Position, double Duration, bool Paused, bool HasVideo, bool HasNext, bool HasPrevious = false)
{
    public static MediaReading? Parse(string? scriptResult)
    {
        if (string.IsNullOrWhiteSpace(scriptResult)) return null;
        try
        {
            using JsonDocument outer = JsonDocument.Parse(scriptResult);
            JsonElement root = outer.RootElement;
            if (root.ValueKind == JsonValueKind.String)
            {
                using JsonDocument inner = JsonDocument.Parse(root.GetString() ?? "");
                return From(inner.RootElement);
            }
            return From(root);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static MediaReading? From(JsonElement o)
    {
        if (o.ValueKind != JsonValueKind.Object) return null;
        return new MediaReading(
            Text(o, "title"), Text(o, "artist"),
            Number(o, "position"), Number(o, "duration"),
            Flag(o, "paused", true), Flag(o, "hasVideo", false), Flag(o, "hasNext", false), Flag(o, "hasPrevious", false));
    }

    private static string Text(JsonElement o, string name) =>
        o.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";

    private static double Number(JsonElement o, string name) =>
        o.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.Number
        && v.TryGetDouble(out double d) && double.IsFinite(d) && d > 0 ? d : 0;

    private static bool Flag(JsonElement o, string name, bool fallback) =>
        o.TryGetProperty(name, out JsonElement v) && v.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? v.GetBoolean()
            : fallback;

    public double Progress => Duration > 0 ? Math.Clamp(Position / Duration, 0, 1) : 0;

    public static string FormatTime(double seconds)
    {
        var t = TimeSpan.FromSeconds(Math.Max(0, double.IsFinite(seconds) ? Math.Floor(seconds) : 0));
        return t.TotalHours >= 1
            ? string.Create(CultureInfo.InvariantCulture, $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}")
            : string.Create(CultureInfo.InvariantCulture, $"{t.Minutes}:{t.Seconds:00}");
    }
}
