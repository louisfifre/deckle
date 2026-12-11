using System.IO;
using System.Text.Json;
using Deckle.Diagnostics;

namespace Deckle.Autocorrect;

public sealed record SurfaceProfileRecord(string Process, int PauseThresholdMs);

public static class SurfaceProfileStore
{
    public const string FileName = "surface-profiles.json";

    private const string StoreName = "surface_profiles";

    public static IReadOnlyList<SurfaceProfileRecord> Load(string path)
    {
        if (!File.Exists(path))
            return Array.Empty<SurfaceProfileRecord>();

        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
            {
                DeckleAutocorrectSource.Log.LearningStoreUnreadable(
                    StoreName, DeckleAutocorrectSource.LearningStoreReasons.NotAnArray,
                    string.Empty, string.Empty);
                return Array.Empty<SurfaceProfileRecord>();
            }

            var records = new List<SurfaceProfileRecord>();
            int skipped = 0;
            foreach (JsonElement item in doc.RootElement.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object)
                {
                    skipped++;
                    continue;
                }
                string process = item.TryGetProperty("process", out JsonElement p)
                    && p.ValueKind == JsonValueKind.String ? p.GetString() ?? "" : "";
                int threshold = item.TryGetProperty("pauseThresholdMs", out JsonElement t)
                    && t.ValueKind == JsonValueKind.Number
                    && t.TryGetInt32(out int parsed) ? parsed : 0;
                if (process.Length == 0)
                {
                    skipped++;
                    continue;
                }
                records.Add(new SurfaceProfileRecord(process, Math.Max(0, threshold)));
            }
            DeckleAutocorrectSource.Log.LearningStoreLoaded(StoreName, records.Count, skipped);
            return records;
        }
        catch (JsonException ex)
        {
            DeckleAutocorrectSource.Log.LearningStoreUnreadable(
                StoreName, DeckleAutocorrectSource.LearningStoreReasons.MalformedJson,
                ExceptionTypeName.Of(ex),
                $"line={ex.LineNumber} byte={ex.BytePositionInLine}");
            return Array.Empty<SurfaceProfileRecord>();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            DeckleAutocorrectSource.Log.LearningStoreUnreadable(
                StoreName, DeckleAutocorrectSource.LearningStoreReasons.ReadFailed,
                ExceptionTypeName.Of(ex), ex.Message);
            return Array.Empty<SurfaceProfileRecord>();
        }
    }
}
