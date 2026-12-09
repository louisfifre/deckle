using System.Net.Http;
using System.Text;
using System.Text.Json.Nodes;
using Deckle.Diagnostics;

namespace Deckle.Anytype;

public sealed partial class SchemaAdminGestures(AnytypeApiClient api, AnytypeSpaceAliases aliases)
{
    private readonly SchemaSnapshotReader _snapshotReader = new(api);

    public async Task<string> PreviewAsync(
        string space,
        JsonObject manifestNode,
        CancellationToken ct = default) =>
        (await PreviewResultAsync(space, manifestNode, ct).ConfigureAwait(false)).Digest;

    // replaceDiffering: an icon or a description the type holds and the manifest
    // words otherwise is rewritten, not left as a note (the plan's prune stage).
    public async Task<SchemaPreviewResult> PreviewResultAsync(
        string space,
        JsonObject manifestNode,
        CancellationToken ct = default,
        bool replaceDiffering = false)
    {
        var started = DateTime.UtcNow;
        string spaceId = aliases.Resolve(space);
        SchemaManifest manifest = SchemaManifest.Parse(manifestNode);
        SchemaSnapshot snapshot = await _snapshotReader.BuildAsync(spaceId, manifest, ct);
        IReadOnlyList<SchemaCollectionObjectInfo> collections =
            await ReadSectionCollectionsAsync(spaceId, manifest, ct);
        SchemaPreview preview = SchemaPlanner.Build(space, spaceId, manifest, snapshot, collections, replaceDiffering);

        DeckleAnytypeSource.Log.GestureCompleted("schema_preview", Elapsed(started));
        return new SchemaPreviewResult(
            preview.Id,
            preview.SpaceAlias,
            preview.Actions
                .Select(action => new SchemaPreviewAction(action.Kind, action.Key, action.Name))
                .ToArray(),
            preview.Conflicts.ToArray(),
            preview.SkippedConflicts.ToArray(),
            SchemaPlanner.Render(preview));
    }

    public async Task<string> ApplyAsync(
        string space,
        string previewId,
        JsonObject manifestNode,
        bool confirm,
        CancellationToken ct = default,
        bool replaceDiffering = false)
    {
        var started = DateTime.UtcNow;
        if (!confirm)
            throw new InvalidOperationException(
                "schema_apply exige confirm:true avec un preview_id relu juste avant.");

        string spaceId = aliases.Resolve(space);
        SchemaManifest manifest = SchemaManifest.Parse(manifestNode);

        // The preview carries no server-side state. Rebuild the exact plan under
        // the write lock and compare its deterministic fingerprint with the one
        // the caller reviewed. A restart therefore loses nothing; a live schema
        // change requires a fresh preview instead of applying an unseen plan.
        using var _ = await api.AcquireWriteScopeAsync("schema_apply", spaceId, ct);
        SchemaSnapshot snapshot = await _snapshotReader.BuildAsync(spaceId, manifest, ct);
        IReadOnlyList<SchemaCollectionObjectInfo> collections =
            await ReadSectionCollectionsAsync(spaceId, manifest, ct);
        SchemaPreview preview = SchemaPlanner.Build(
            space, spaceId, manifest, snapshot, collections, replaceDiffering);
        if (!string.Equals(preview.Id, previewId, StringComparison.Ordinal))
            throw new InvalidOperationException(
                "Le manifeste ou l'état Anytype a changé depuis le preview. Relance schema_preview.");
        if (preview.Conflicts.Count > 0)
            throw new InvalidOperationException(
                "Preview avec conflit : schema_apply refusé. Corrige le manifeste puis relance schema_preview.");

        // A write that fails leaves the earlier ones in the space. The caller
        // gets what was written before the error, so it knows where the space
        // stands; a fresh preview then plans what remains.
        var applied = new List<string>();
        try
        {
            await WriteAsync(preview, snapshot, spaceId, applied, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new InvalidOperationException(InterruptedReport(applied, ex), ex);
        }

        DeckleAnytypeSource.Log.GestureCompleted("schema_apply", Elapsed(started));
        return applied.Count == 0
            ? $"Schéma inchangé : preview {previewId} ne contenait rien à appliquer."
            : "Schéma appliqué :\n" + string.Join("\n", applied.Select(a => "- " + a));
    }

    private static string InterruptedReport(IReadOnlyList<string> applied, Exception ex)
    {
        var sb = new StringBuilder("Schéma appliqué en partie : une écriture a échoué.\n");
        sb.Append("Erreur : ").Append(ex.Message).Append('\n');
        if (applied.Count == 0)
            sb.Append("Rien n'a été écrit avant l'erreur.\n");
        else
        {
            sb.Append("Écrit avant l'erreur :\n");
            foreach (string line in applied)
                sb.Append("- ").Append(line).Append('\n');
        }
        sb.Append("Relance schema_preview : il montre ce qui reste à faire.");
        return sb.ToString();
    }

    private async Task WriteAsync(
        SchemaPreview preview,
        SchemaSnapshot snapshot,
        string spaceId,
        List<string> applied,
        CancellationToken ct)
    {
        var propertiesByKey = snapshot.Properties.ToDictionary(
            p => p.Key, p => p.Value, StringComparer.Ordinal);
        var typesByKey = snapshot.Types.ToDictionary(
            t => t.Key, t => t.Value, StringComparer.Ordinal);
        var setIconKeys = preview.Actions
            .Where(action => action.Kind == "set_icon")
            .Select(action => action.Key)
            .ToHashSet(StringComparer.Ordinal);
        var createdTypeKeys = new HashSet<string>(StringComparer.Ordinal);

        // Renames first: the type PATCH below rebuilds property links from the
        // live names, so they must already be the manifest's. A type is renamed
        // with its plural; a property with its name alone. A rename the server
        // refuses (a native of a space the bot only edits) keeps the live name
        // and the run goes on (EditRefusal).
        foreach (PropertySpec spec in preview.Manifest.Properties)
        {
            if (!preview.Actions.Any(a => a.Kind == "rename" && a.Key == $"property:{spec.Key}")) continue;
            SchemaPropertyInfo live = propertiesByKey[spec.Key];
            if (!await EditRefusal.TryAsync(
                    () => api.UpdatePropertyAsync(preview.SpaceId, live.Id, new JsonObject { ["name"] = spec.Name }, ct),
                    $"renommer la propriété {spec.Key} · {live.Name} → {spec.Name}", applied))
                continue;
            propertiesByKey[spec.Key] = live with { Name = spec.Name };
            applied.Add($"propriété renommée {spec.Key} · {live.Name} → {spec.Name}");
        }

        foreach (TypeSpec spec in preview.Manifest.Types)
        {
            if (!preview.Actions.Any(a => a.Kind == "rename" && a.Key == $"type:{spec.Key}")) continue;
            SchemaTypeInfo live = typesByKey[spec.Key];
            if (!await EditRefusal.TryAsync(
                    () => api.UpdateTypeAsync(
                        preview.SpaceId,
                        live.Id,
                        new JsonObject { ["name"] = spec.Name, ["plural_name"] = spec.PluralName },
                        ct),
                    $"renommer le type {spec.Key} · {live.Name} → {spec.Name}", applied))
                continue;
            typesByKey[spec.Key] = live with { Name = spec.Name, PluralName = spec.PluralName };
            applied.Add($"type renommé {spec.Key} · {live.Name} → {spec.Name}");
        }

        foreach (PropertySpec spec in preview.Manifest.Properties)
        {
            if (propertiesByKey.ContainsKey(spec.Key)) continue;

            JsonObject created = await api.CreatePropertyAsync(
                preview.SpaceId,
                new JsonObject
                {
                    ["key"] = spec.Key,
                    ["name"] = spec.Name,
                    ["format"] = spec.Format,
                },
                ct);

            JsonObject createdObject = SchemaApiJson.Payload(created);
            RequireKey("la propriété", spec.Key, createdObject);
            string id = SchemaApiJson.Id(createdObject);
            propertiesByKey[spec.Key] = new SchemaPropertyInfo(
                id,
                SchemaPlanner.OrDefault(SchemaApiJson.Str(createdObject, "key"), spec.Key),
                SchemaPlanner.OrDefault(SchemaApiJson.Str(createdObject, "name"), spec.Name),
                SchemaPlanner.OrDefault(SchemaApiJson.Str(createdObject, "format"), spec.Format));
            applied.Add($"propriété créée {spec.Key}");
        }

        foreach (PropertySpec spec in preview.Manifest.Properties)
        {
            if (!SchemaPlanner.IsTagFormat(spec.Format) || spec.Tags.Count == 0) continue;
            if (!propertiesByKey.TryGetValue(spec.Key, out SchemaPropertyInfo? property) || property.Id.Length == 0)
                throw new InvalidOperationException(
                    $"Impossible de créer les tags de « {spec.Key} » : id de propriété introuvable.");

            IReadOnlyDictionary<string, SchemaTagInfo> existingTags =
                snapshot.TagsByProperty.TryGetValue(spec.Key, out var tags)
                    ? tags
                    : new Dictionary<string, SchemaTagInfo>(StringComparer.Ordinal);

            foreach (TagSpec tag in spec.Tags)
            {
                if (SchemaPlanner.HasTag(existingTags, tag)) continue;

                var payload = new JsonObject
                {
                    ["name"] = tag.Name,
                    ["color"] = tag.Color ?? "grey",
                };
                // A declared key is sent so the option's wire key is the one
                // DevSpace speaks; without it the server derives its own.
                if (tag.Key is not null) payload["key"] = tag.Key;
                // An option added to a property the space already held changes
                // that property, which may be the owner's native.
                Task AddTag() => api.CreatePropertyTagAsync(preview.SpaceId, property.Id, payload, ct);
                if (snapshot.Properties.ContainsKey(spec.Key))
                {
                    if (!await EditRefusal.TryAsync(AddTag, $"ajouter l'option {spec.Key}:{tag.Name}", applied)) continue;
                }
                else
                    await AddTag();
                applied.Add($"tag créé {spec.Key}:{tag.Name}");
            }
        }

        foreach (TypeSpec spec in preview.Manifest.Types)
        {
            if (typesByKey.ContainsKey(spec.Key)) continue;

            // v1 refuses to create a collection-layout type (« invalid type
            // layout »), and a layout cannot be changed afterwards (measured on
            // anytype-cli 0.5.0, 2026-11-09). v2 creates it, bare; the loop below
            // attaches the properties and the icon through v1 like any other type.
            if (spec.Layout == "collection")
            {
                await api.V2.SendAsync(
                    new AnytypeV2Request(
                        HttpMethod.Post,
                        "types",
                        new JsonObject
                        {
                            ["api_key"] = spec.Key,
                            ["name"] = spec.Name,
                            ["plural_name"] = spec.PluralName,
                            ["layout"] = spec.Layout,
                        },
                        IdempotencyKey: Guid.NewGuid().ToString("N"),
                        SpaceId: spaceId),
                    ct).ConfigureAwait(false);

                SchemaSnapshot reread = await _snapshotReader.ReadAsync(spaceId, null, ct).ConfigureAwait(false);
                typesByKey[spec.Key] = reread.Types.TryGetValue(spec.Key, out SchemaTypeInfo? made)
                    ? made
                    : throw new InvalidOperationException(
                        $"Le type « {spec.Key} » créé en v2 est introuvable en v1.");
                applied.Add($"type créé {spec.Key} (v2, layout {spec.Layout})");
                continue;
            }

            IReadOnlyList<SchemaPropertyLinkInfo> links = SchemaPlanner.RequestedPropertyLinks(spec, propertiesByKey);

            JsonObject created = await api.CreateTypeAsync(
                preview.SpaceId,
                SchemaPlanner.TypeCreatePayload(spec, links),
                ct);

            JsonObject createdObject = SchemaApiJson.Payload(created);
            RequireKey("le type", spec.Key, createdObject);
            string id = SchemaApiJson.Id(createdObject);
            IReadOnlyList<SchemaPropertyLinkInfo> createdLinks = SchemaApiJson.PropertyLinks(createdObject);
            typesByKey[spec.Key] = new SchemaTypeInfo(
                id,
                spec.Key,
                SchemaPlanner.OrDefault(SchemaApiJson.Str(createdObject, "name"), spec.Name),
                SchemaPlanner.OrDefault(SchemaApiJson.Str(createdObject, "plural_name"), spec.PluralName),
                SchemaPlanner.OrDefault(SchemaApiJson.Str(createdObject, "layout"), spec.Layout),
                SchemaApiJson.TypeIcon(createdObject) ?? spec.Icon?.ToInfo(),
                createdLinks.Count > 0 ? createdLinks : links);
            createdTypeKeys.Add(spec.Key);
            applied.Add($"type créé {spec.Key}");
            if (spec.Icon is not null)
                applied.Add($"icône définie {spec.Key} · {spec.Icon.Display}");
        }

        foreach (TypeSpec type in preview.Manifest.Types)
        {
            if (!typesByKey.TryGetValue(type.Key, out SchemaTypeInfo? liveType) || liveType.Id.Length == 0)
                throw new InvalidOperationException(
                    $"Impossible d'attacher les propriétés à « {type.Key} » : id de type introuvable.");

            // The regular list is re-posted whole, in manifest order, whenever
            // it differs from the live one: the API replaces recommendedRelations
            // with the array it receives, minus the header keys, and leaves the
            // hidden bucket alone — so header and hidden survive the rewrite.
            var payload = new JsonObject();
            string propertiesOutcome = string.Empty;
            if (type.Properties.Count > 0)
            {
                SchemaPlanner.TypePropertyDiff diff =
                    SchemaPlanner.DiffTypeProperties(type, liveType, propertiesByKey);
                if (diff.Changed)
                {
                    payload["name"] = SchemaPlanner.OrDefault(liveType.Name, type.Name);
                    payload["plural_name"] = SchemaPlanner.OrDefault(liveType.PluralName, type.PluralName);
                    payload["properties"] = SchemaPlanner.PropertyLinkArray(
                        SchemaPlanner.RequestedPropertyLinks(type, propertiesByKey));
                    propertiesOutcome = DescribePropertyDiff(diff);
                }
            }

            bool iconChanged = type.Icon is not null
                && setIconKeys.Contains(type.Key)
                && !createdTypeKeys.Contains(type.Key);
            if (iconChanged)
                payload["icon"] = type.Icon!.ToPayload();

            if (payload.Count == 0) continue;

            // A type this run created is the bot's own: a refusal there is a real
            // failure. One the space held may be the owner's native.
            Task Patch() => api.UpdateTypeAsync(preview.SpaceId, liveType.Id, payload, ct);
            if (createdTypeKeys.Contains(type.Key))
                await Patch();
            else if (!await EditRefusal.TryAsync(Patch, $"aligner le type {type.Key}"
                    + (propertiesOutcome.Length > 0 ? $" · {propertiesOutcome}" : "")
                    + (iconChanged ? $" · icône {type.Icon!.Display}" : ""), applied))
                continue;
            if (propertiesOutcome.Length > 0)
                applied.Add($"propriétés alignées sur le manifeste · {type.Key} · {propertiesOutcome}");
            if (iconChanged)
                applied.Add($"icône définie {type.Key} · {type.Icon!.Display}");
        }

        // Descriptions after types exist: the REST type surface has no
        // description field, but a type IS an object, so the write goes through
        // PATCH /objects/{typeId} — the same ObjectSetDetails path the app
        // uses. Planned when the live description is empty, or when it differs
        // and the run replaces what differs (the plan's prune stage); otherwise
        // an existing different text is left as it is.
        var setDescriptionKeys = preview.Actions
            .Where(action => action.Kind == "set_description")
            .Select(action => action.Key)
            .ToHashSet(StringComparer.Ordinal);

        foreach (TypeSpec type in preview.Manifest.Types)
        {
            if (type.Description is null || !setDescriptionKeys.Contains(type.Key)) continue;
            if (!typesByKey.TryGetValue(type.Key, out SchemaTypeInfo? described) || described.Id.Length == 0)
                throw new InvalidOperationException(
                    $"Impossible d'écrire la description de « {type.Key} » : id de type introuvable.");

            Task Describe() => api.UpdateObjectAsync(
                preview.SpaceId,
                described.Id,
                new JsonObject
                {
                    ["properties"] = new JsonArray
                    {
                        new JsonObject { ["key"] = "description", ["text"] = type.Description },
                    },
                },
                ct);
            if (createdTypeKeys.Contains(type.Key))
                await Describe();
            else if (!await EditRefusal.TryAsync(Describe, $"décrire le type {type.Key}", applied))
                continue;
            applied.Add($"description définie {type.Key}");
        }

        // Sections after types: a member id may belong to a type this very
        // apply just created. The live plan decides reuse vs creation; the
        // member add re-posts the full type list because membership cannot be
        // read here — the list endpoint is additive set-union, the same
        // contract anytype_collection_add ships on, so a re-add neither fails
        // nor duplicates. Never a removal, never a rename.
        var sectionIds = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach ((string name, string id) in preview.SectionCollections)
            sectionIds[name] = id;

        foreach (SectionSpec section in preview.Manifest.Sections)
        {
            if (!sectionIds.TryGetValue(section.Name, out string? collectionId))
            {
                var payload = new JsonObject
                {
                    ["type_key"] = "collection",
                    ["name"] = section.Name,
                };
                if (section.Icon is not null)
                    payload["icon"] = section.Icon.ToPayload();

                JsonObject created = await api.CreateObjectAsync(preview.SpaceId, payload, ct);
                collectionId = SchemaApiJson.Id(created);
                if (collectionId.Length == 0)
                    throw new InvalidOperationException(
                        $"Impossible de créer la section « {section.Name} » : id introuvable dans la réponse Anytype.");
                sectionIds[section.Name] = collectionId;
                applied.Add($"section créée {section.Name}");
                if (section.Icon is not null)
                    applied.Add($"icône définie {section.Name} · {section.Icon.Display}");
            }

            // Member ids come from the schema snapshot, never from NameResolver:
            // object search does not return type objects.
            var memberIds = new List<string>(section.Types.Count);
            foreach (string typeKey in section.Types)
            {
                if (!typesByKey.TryGetValue(typeKey, out SchemaTypeInfo? type) || type.Id.Length == 0)
                    throw new InvalidOperationException(
                        $"Impossible de remplir la section « {section.Name} » : id du type « {typeKey} » introuvable.");
                memberIds.Add(type.Id);
            }

            await api.AddToCollectionAsync(preview.SpaceId, sectionIds[section.Name], memberIds, ct);
            applied.Add($"types ajoutés à {section.Name} · {string.Join(", ", section.Types)}");
        }
    }

    // Anytype answers a creation with the key it kept, which is not always the
    // one asked: a key still held by a deleted native type comes back suffixed
    // (`task_2`, 2026-11-11). Every command finds a type or a property by its
    // key, so a different key is a failure, said at once and with the id.
    private static void RequireKey(string kind, string asked, JsonObject created)
    {
        string kept = SchemaApiJson.Str(created, "key");
        if (kept.Length == 0 || string.Equals(kept, asked, StringComparison.Ordinal)) return;
        throw new InvalidOperationException(
            $"Anytype a créé {kind} sous la clé « {kept} » au lieu de « {asked} » " +
            $"(id {SchemaApiJson.Id(created)}) : la clé demandée est déjà prise dans cet espace. " +
            $"Supprime « {kept} » dans l'app ; si « {asked} » était un type ou une propriété native " +
            "supprimée, repars d'un espace neuf.");
    }

    // The type filter keeps collection-LAYOUT domain types (floor…) out, and
    // the type-key check below re-asserts it on each hit.
    private async Task<IReadOnlyList<SchemaCollectionObjectInfo>> ReadSectionCollectionsAsync(
        string spaceId, SchemaManifest manifest, CancellationToken ct)
    {
        if (manifest.Sections.Count == 0) return [];

        IReadOnlyList<JsonObject> hits = await ObjectListing.AllOfTypesAsync(api, spaceId, ["collection"], ct);
        var result = new List<SchemaCollectionObjectInfo>();
        foreach (JsonObject obj in hits)
        {
            if (!string.Equals(
                    obj["type"]?["key"]?.GetValue<string>() ?? "",
                    "collection",
                    StringComparison.Ordinal))
                continue;

            string id = SchemaApiJson.Id(obj);
            string name = SchemaApiJson.Str(obj, "name");
            if (id.Length > 0 && name.Length > 0)
                result.Add(new SchemaCollectionObjectInfo(id, name));
        }
        return result;
    }

    private static string DescribePropertyDiff(SchemaPlanner.TypePropertyDiff diff)
    {
        var parts = new List<string>();
        foreach (string key in diff.Attached) parts.Add("+" + key);
        foreach (string key in diff.Detached) parts.Add("−" + key);
        if (diff.Reordered) parts.Add("ordre");
        return string.Join(" ", parts);
    }

    private static double Elapsed(DateTime startUtc) =>
        (DateTime.UtcNow - startUtc).TotalMilliseconds;
}
