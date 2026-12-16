using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Deckle.Autocorrect;

namespace Deckle.Autocorrect.Lab;

public readonly record struct CorpusEntry(
    SentenceRecord Record, bool HistoryPresent, string Process = "", string Day = "");

public static class CorpusReader
{
    public static IEnumerable<CorpusEntry> Read(string path)
    {
        foreach (string line in File.ReadLines(path))
            if (TryParse(line, out CorpusEntry entry))
                yield return entry;
    }

    public static bool TryParse(string line, out CorpusEntry entry)
    {
        entry = default;
        string trimmed = line.Trim();
        if (trimmed.Length == 0)
            return false;

        try
        {
            using var doc = JsonDocument.Parse(trimmed);
            if (!doc.RootElement.TryGetProperty("payload", out JsonElement payload))
                return false;

            string typed = String(payload, "typed");
            string final = String(payload, "final");
            if (typed.Length == 0 && final.Length == 0)
                return false;

            bool historyPresent = payload.TryGetProperty("history", out _);

            string closure = String(payload, "closure");
            if (closure.Length == 0)
                closure = "sentence";

            string stamp = String(doc.RootElement, "timestamp");
            string day = stamp.Length >= 10 ? stamp[..10] : string.Empty;

            var record = new SentenceRecord(
                typed, final, String(payload, "history"), closure, String(payload, "timing"));
            entry = new CorpusEntry(record, historyPresent, String(payload, "process"), day);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static string String(JsonElement obj, string key) =>
        obj.TryGetProperty(key, out JsonElement value) ? value.GetString() ?? string.Empty : string.Empty;
}
