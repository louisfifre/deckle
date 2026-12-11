using System.IO;
using System.Text.Json;
using Deckle.Diagnostics;

namespace Deckle.Autocorrect;

public sealed record MistouchFamilyRecord(string Signature, string Kind, string Punctuation = "");

public static class MistouchFamilyKinds
{
    public const string BoundaryApostrophe = "boundary_apostrophe";

    public const string BoundaryMissingSpace = "boundary_missing_space";
}

public static class MistouchFamilyStore
{
    public const string FileName = "mistouch-families.json";

    private const string StoreName = "mistouch_families";

    public static IReadOnlyList<MistouchFamilyRecord> Load(string path)
    {
        if (!File.Exists(path))
            return Array.Empty<MistouchFamilyRecord>();

        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
            {
                DeckleAutocorrectSource.Log.LearningStoreUnreadable(
                    StoreName, DeckleAutocorrectSource.LearningStoreReasons.NotAnArray,
                    string.Empty, string.Empty);
                return Array.Empty<MistouchFamilyRecord>();
            }

            var records = new List<MistouchFamilyRecord>();
            int skipped = 0;
            foreach (JsonElement item in doc.RootElement.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object)
                {
                    skipped++;
                    continue;
                }
                string signature = Str(item, "signature");
                string kind = Str(item, "kind");
                if (signature.Length == 0 || kind.Length == 0)
                {
                    skipped++;
                    continue;
                }
                records.Add(new MistouchFamilyRecord(signature, kind, Str(item, "punctuation")));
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
            return Array.Empty<MistouchFamilyRecord>();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            DeckleAutocorrectSource.Log.LearningStoreUnreadable(
                StoreName, DeckleAutocorrectSource.LearningStoreReasons.ReadFailed,
                ExceptionTypeName.Of(ex), ex.Message);
            return Array.Empty<MistouchFamilyRecord>();
        }
    }

    private static string Str(JsonElement obj, string key) =>
        obj.TryGetProperty(key, out JsonElement v) && v.ValueKind == JsonValueKind.String
            ? v.GetString() ?? string.Empty
            : string.Empty;
}
