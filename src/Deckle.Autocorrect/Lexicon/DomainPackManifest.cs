using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Deckle.Diagnostics;

namespace Deckle.Autocorrect;

public sealed record DomainPackManifest
{
    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
    };

    public string Id { get; init; } = string.Empty;

    public int ShippedForms { get; init; }

    public int PromotedForms { get; init; }

    public int RefusedAboveThreshold { get; init; }

    public int RefusedByJudge { get; init; }

    public int PendingJudgment { get; init; }

    public int AlreadyInBaseLexicon { get; init; }

    [JsonIgnore]
    public int RefusedForms => RefusedAboveThreshold + RefusedByJudge;

    public static DomainPackManifest? TryLoad(string dataDir, DomainPack pack)
    {
        string path = Path.Combine(dataDir, pack.ManifestFileName);
        if (!File.Exists(path))
            return null;

        try
        {
            return JsonSerializer.Deserialize<DomainPackManifest>(
                File.ReadAllText(path), _jsonOptions);
        }
        catch (JsonException ex)
        {
            DeckleAutocorrectSource.Log.DomainPackManifestUnreadable(
                pack.Id, ExceptionTypeName.Of(ex), ex.Message);
            return null;
        }
    }

    public void Write(string path) =>
        File.WriteAllText(path, JsonSerializer.Serialize(this, _jsonOptions));
}
