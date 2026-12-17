using System.Text.Json;
using Deckle.Diagnostics;

namespace Deckle.Modules;

public static class PresenceFile
{
    private const int CurrentVersion = 2;

    private sealed record Payload(int Version, List<string> Present, List<string>? Known = null);

    private static readonly JsonSerializerOptions _options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };

    public static PresenceChoice? LoadFrom(string path)
    {
        if (!File.Exists(path)) return null;
        try
        {
            var payload = JsonSerializer.Deserialize<Payload>(File.ReadAllText(path), _options);
            if (payload?.Present is null)
            {
                DeckleModulesSource.Log.PresenceLoadFailed(
                    DeckleModulesSource.PresenceLoadFailureReasons.PresentListMissing);
                return null;
            }

            return new PresenceChoice(
                new HashSet<string>(payload.Present, StringComparer.Ordinal),
                new HashSet<string>(payload.Known ?? [], StringComparer.Ordinal));
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            DeckleModulesSource.Log.PresenceLoadFailed(ExceptionTypeName.Of(ex));
            return null;
        }
    }

    public static void SaveTo(
        string path, IReadOnlyCollection<string> present, IReadOnlyCollection<string> known)
    {
        string json = JsonSerializer.Serialize(
            new Payload(
                CurrentVersion,
                present.OrderBy(id => id, StringComparer.Ordinal).ToList(),
                known.OrderBy(id => id, StringComparer.Ordinal).ToList()),
            _options);

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string tmp = path + ".tmp";
        File.WriteAllText(tmp, json);
        File.Move(tmp, path, overwrite: true);
    }
}
