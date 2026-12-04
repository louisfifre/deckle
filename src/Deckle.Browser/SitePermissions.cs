using System.Text.Json;

namespace Deckle.Browser;

public enum PermissionKind { Camera, Microphone, Geolocation, Notifications, ClipboardRead, Other, ExternalApp }

public enum PermissionDecision { Allow, Block }

/// <summary>One stored answer, as the site settings list it.</summary>
public sealed record StoredPermission(string Origin, PermissionKind Kind, PermissionDecision Decision, string Scheme = "");

// What the person answered when a site asked for a permission: per origin and
// per kind, Allow or Block. No stored answer means the browser asks. Kept as
// JSON in a file; a missing or corrupt file is an empty store, never an
// exception.
public sealed class SitePermissions
{
    private readonly Dictionary<(string Origin, PermissionKind Kind, string Scheme), PermissionDecision> _answers = [];

    private sealed record Entry(string? Origin, string? Kind, string? Decision, string? Scheme = null);

    public PermissionDecision? Get(string origin, PermissionKind kind, string scheme = "") =>
        _answers.TryGetValue((Key(origin), kind, Key(scheme)), out PermissionDecision d) ? d : null;

    public void Set(string origin, PermissionKind kind, PermissionDecision decision, string scheme = "") =>
        _answers[(Key(origin), kind, Key(scheme))] = decision;

    public bool Remove(string origin, PermissionKind kind, string scheme = "") => _answers.Remove((Key(origin), kind, Key(scheme)));

    /// <summary>The stored answers of one origin, in kind order.</summary>
    public IReadOnlyList<StoredPermission> ForOrigin(string origin)
    {
        string key = Key(origin);
        return [.. _answers.Where(a => a.Key.Origin == key)
                           .OrderBy(a => a.Key.Kind)
                           .ThenBy(a => a.Key.Scheme, StringComparer.Ordinal)
                           .Select(a => new StoredPermission(a.Key.Origin, a.Key.Kind, a.Value, a.Key.Scheme))];
    }

    public IReadOnlyList<StoredPermission> All() =>
        [.. _answers.OrderBy(a => a.Key.Kind).ThenBy(a => a.Key.Scheme, StringComparer.Ordinal).ThenBy(a => a.Key.Origin, StringComparer.Ordinal)
                    .Select(a => new StoredPermission(a.Key.Origin, a.Key.Kind, a.Value, a.Key.Scheme))];

    public int Count => _answers.Count;

    private static string Key(string origin) => origin.Trim().ToLowerInvariant();

    public void Save(string path)
    {
        List<Entry> entries = [.. _answers.Select(a => new Entry(a.Key.Origin, a.Key.Kind.ToString(), a.Value.ToString(), a.Key.Scheme.Length > 0 ? a.Key.Scheme : null))];
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(entries));
        File.Move(temp, path, overwrite: true);
    }

    public static SitePermissions Load(string path)
    {
        var store = new SitePermissions();
        try
        {
            if (!File.Exists(path)) return store;
            List<Entry>? entries = JsonSerializer.Deserialize<List<Entry>>(File.ReadAllText(path));
            foreach (Entry e in entries ?? [])
            {
                if (e.Origin is { Length: > 0 }
                    && Enum.TryParse(e.Kind, out PermissionKind kind)
                    && Enum.TryParse(e.Decision, out PermissionDecision decision))
                    store.Set(e.Origin, kind, decision, e.Scheme ?? "");
            }
            return store;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException
                                       or NotSupportedException or ArgumentException)
        {
            return new SitePermissions();
        }
    }
}
