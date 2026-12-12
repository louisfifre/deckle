using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace Deckle.Anytype;

public sealed record SpaceCleanPreview(
    string PreviewId,
    string SpaceAlias,
    IReadOnlyList<SchemaPreviewAction> Removals,
    IReadOnlyList<string> Kept,
    string Rendered);

// Cleans a fresh space of what Anytype ships in it, so a plan starts from a clean
// base: the example types, the example properties (camera, aperture, album…) and
// the example templates. A preview lists every removal; an apply on its id and a
// confirmation does them, then reads the space again.
//
// What it may remove comes from a proof on a throwaway space the bot owned
// (2026-12-02, the Anytype document « Preuve : ce que le propriétaire d'un espace
// Anytype neuf peut supprimer »):
//
//   • Only the owner's key removes them; an editor is refused 403 (2026-11-14).
//   • The server keeps the types and properties the app needs (page, collection,
//     template, participant, the media types; creator, description, done…) and
//     still answers 200, and a dry run does not tell either. So this lists only
//     what the proof saw leave, and the apply reads the space again to say what
//     stayed.
//   • A removed type or property is not restored through the API, only from the
//     app's bin (not seen). A removed type's key is reserved for ever; a removed
//     property can come back under its key, except tag. Templates go to the bin
//     and come back with POST objects/{id}/restore.
//
// It never names a key it does not know, so it cannot remove what a plan or a
// person created.
public sealed class SpaceCleanGestures(AnytypeApiClient api, AnytypeSpaceAliases aliases)
{
    // What the owner removed in the proof. Anything else Anytype ships stays.
    internal static readonly IReadOnlyList<string> RemovableTypes = ["note", "project", "task"];

    internal static readonly IReadOnlyList<string> RemovableProperties =
    [
        "aperture", "artist", "assignee", "audio_album", "audio_album_track_number", "audio_genre",
        "audio_lyrics", "camera", "camera_iso", "due_date", "exposure", "focal_ratio", "linked_projects",
        "released_year", "status", "tag",
    ];

    // Kept unless the caller says otherwise: Deckle's project-management gestures
    // and plans use these keys, and none of them comes back once removed.
    public static readonly IReadOnlyList<string> DefaultKeep = ["project", "task", "tag"];

    public async Task<SpaceCleanPreview> PreviewAsync(
        string space, IReadOnlyCollection<string>? keep, CancellationToken ct = default)
    {
        var v2 = new PlanApi(api.V2, aliases.Resolve(space));
        IReadOnlyCollection<string> kept = keep ?? DefaultKeep;

        var removals = new List<SchemaPreviewAction>();
        // Templates first: they point at the types that go after them.
        foreach (JsonObject template in await v2.ListAsync("templates", null, ct).ConfigureAwait(false))
        {
            string id = Str(template, "id");
            JsonObject? read = await v2.TryGetAsync(PlanApi.ObjectPath(id), ct).ConfigureAwait(false);
            // The app's own templates carry how they were imported; one a person or
            // a plan wrote carries none.
            if (read?["properties"]?["import_type"] is null) continue;
            string name = Str(template, "name");
            removals.Add(new SchemaPreviewAction("template_delete", id,
                $"modèle « {(name.Length == 0 ? "sans nom" : name)} » ({Str(template, "template_for")})"));
        }

        var liveTypes = (await v2.ListAsync("types", null, ct).ConfigureAwait(false)).Select(t => Str(t, "key")).ToHashSet();
        var liveProperties = (await v2.ListAsync("properties", null, ct).ConfigureAwait(false)).Select(p => Str(p, "key")).ToHashSet();
        foreach (string key in RemovableTypes.Where(k => liveTypes.Contains(k) && !kept.Contains(k)))
            removals.Add(new SchemaPreviewAction("type_delete", key, $"type {key}"));
        foreach (string key in RemovableProperties.Where(k => liveProperties.Contains(k) && !kept.Contains(k)))
            removals.Add(new SchemaPreviewAction("property_delete", key, $"propriété {key}"));

        var keptLines = new List<string>();
        foreach (string key in kept.Where(k => liveTypes.Contains(k) || liveProperties.Contains(k)))
            keptLines.Add($"{key} : gardé à la demande (keep){(DefaultKeep.Contains(key) && keep is null ? ", car Deckle s'en sert et sa clé ne revient pas" : "")}");
        int serverTypes = liveTypes.Count(k => !RemovableTypes.Contains(k));
        int serverProperties = liveProperties.Count(k => !RemovableProperties.Contains(k));
        if (serverTypes + serverProperties > 0)
            keptLines.Add($"{serverTypes} type(s) et {serverProperties} propriété(s) que le serveur garde pour l'application (page, collection, modèle, membre, médias ; créateur, description, fait…)");

        var digest = new StringBuilder(space);
        foreach (SchemaPreviewAction removal in removals) digest.Append('\n').Append(removal.Kind).Append('|').Append(removal.Key);
        string previewId = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(digest.ToString()))).ToLowerInvariant();
        return new SpaceCleanPreview(previewId, space, removals, keptLines, Render(space, removals, keptLines));
    }

    public async Task<string> ApplyAsync(
        string space, string previewId, IReadOnlyCollection<string>? keep, bool confirm, CancellationToken ct = default)
    {
        if (!confirm)
            throw new InvalidOperationException("space_clean_apply exige confirm:true avec un preview_id relu juste avant.");

        string spaceId = aliases.Resolve(space);
        using IDisposable _ = await api.AcquireWriteScopeAsync("space_clean_apply", spaceId, ct).ConfigureAwait(false);
        SpaceCleanPreview preview = await PreviewAsync(space, keep, ct).ConfigureAwait(false);
        if (!string.Equals(preview.PreviewId, previewId, StringComparison.Ordinal))
            throw new InvalidOperationException("L'espace a changé depuis le preview. Relance space_clean_preview.");

        var v2 = new PlanApi(api.V2, spaceId);
        var log = new List<string>();
        foreach (SchemaPreviewAction removal in preview.Removals)
        {
            string path = removal.Kind switch
            {
                "template_delete" => PlanApi.ObjectPath(removal.Key),
                "type_delete" => $"types/{Uri.EscapeDataString(removal.Key)}",
                _ => $"properties/{Uri.EscapeDataString(removal.Key)}",
            };
            try
            {
                await v2.SendAsync(HttpMethod.Delete, path, null, ct).ConfigureAwait(false);
                log.Add($"supprimé : {removal.Name}");
            }
            catch (AnytypeV2Exception ex) when (ex.Status is 403 or 404 or 409)
            {
                log.Add($"refusé ({ex.Status}) : {removal.Name} — {ex.ApiMessage ?? ex.Message}");
            }
        }

        // The server answers 200 to a removal it does not do: only a second read tells.
        SpaceCleanPreview after = await PreviewAsync(space, keep, ct).ConfigureAwait(false);
        foreach (SchemaPreviewAction left in after.Removals)
            log.Add($"resté malgré la réponse du serveur : {left.Name}");
        log.Add(after.Removals.Count == 0
            ? "L'espace est propre : plus rien à retirer."
            : $"{after.Removals.Count} élément(s) restent ; un nouveau preview les liste.");
        return string.Join("\n", log);
    }

    private static string Render(string space, IReadOnlyList<SchemaPreviewAction> removals, IReadOnlyList<string> kept)
    {
        var text = new StringBuilder();
        if (removals.Count == 0)
            text.Append($"Espace « {space} » : rien à retirer.\n");
        else
        {
            text.Append($"Espace « {space} » : {removals.Count} élément(s) partiraient.\n");
            foreach (SchemaPreviewAction removal in removals) text.Append("  - ").Append(removal.Name).Append('\n');
            text.Append("Irréversible : un type ou une propriété retiré ne revient pas par l'API (seulement depuis la corbeille de l'application, non vérifié) ; " +
                "la clé d'un type retiré ne peut plus resservir. Les modèles vont à la corbeille et se restaurent.\n");
        }
        if (kept.Count > 0)
        {
            text.Append("Gardé :\n");
            foreach (string line in kept) text.Append("  - ").Append(line).Append('\n');
        }
        return text.ToString().TrimEnd();
    }

    private static string Str(JsonObject? node, string key) => node?[key]?.GetValue<string>() ?? "";
}
