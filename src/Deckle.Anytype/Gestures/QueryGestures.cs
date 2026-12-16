using System.Text;
using System.Text.Json.Nodes;
using Deckle.Anytype;
using Deckle.Diagnostics;

namespace Deckle.Anytype;

public sealed class QueryGestures(AnytypeApiClient api, NameResolver resolver, AnytypeV2Client v2)
{
    readonly LiveTagResolver _liveTags = new(api);
    readonly AnytypeV2ObjectReader _reader = new(v2);
    readonly AnytypeV2Writer _writer = new(v2);
    readonly AnytypeV2Searcher _searcher = new(v2);

    const int MaxBatchOps = 512;

    public const int PreviewLines = 3;

    public async Task<string> SearchAsync(
        string text,
        IReadOnlyList<string>? typeKeys = null,
        bool context = false,
        CancellationToken ct = default)
    {
        var started = DateTime.UtcNow;

        JsonObject root = await api.SearchAsync(text, typeKeys, limit: 20, ct: ct);
        JsonArray hits = root["data"]?.AsArray() ?? [];

        var sb = new StringBuilder();
        foreach (JsonNode? node in hits)
        {
            if (node is not JsonObject o) continue;
            string typeKey = QueryProp.TypeKey(o) ?? "?";
            sb.Append(typeKey).Append(" · ").Append(QueryProp.Name(o));

            if (context)
            {
                if (typeKey is DevSpace.Types.Project or DevSpace.Types.Task)
                    AppendSearchProperty(sb, o, DevSpace.Props.DoneDefinition, "Définition de fini");

                string snippet = QueryProp.Snippet(o);
                if (snippet.Length > 0)
                    sb.Append('\n').Append("Aperçu :\n").Append(snippet);
            }

            sb.Append('\n');
        }

        string digest = sb.ToString().TrimEnd();
        if (digest.Length == 0) digest = "Aucun résultat.";

        DeckleAnytypeSource.Log.GestureCompleted("search", Elapsed(started));
        return digest;
    }

    static void AppendSearchProperty(StringBuilder sb, JsonObject obj, string key, string label)
    {
        string? value = QueryProp.Render(obj, key);
        if (!string.IsNullOrWhiteSpace(value))
            sb.Append('\n').Append(label).Append(" : ").Append(value.Trim());
    }

    public async Task<string> CompleteAsync(
        string selector, bool value = true, CancellationToken ct = default)
    {
        var started = DateTime.UtcNow;

        string id = await resolver.ResolveAsync(
            selector, [DevSpace.Types.Project, DevSpace.Types.Task], NameMatch.Exact, ct);

        using var _ = await api.AcquireWriteScopeAsync("complete", id, ct);
        JsonObject obj = await api.GetObjectAsync(id, ct);
        string type = QueryProp.TypeKey(obj) ?? "";
        if (type == DevSpace.Types.Project)
            throw new InvalidOperationException(
                $"Refusé : {QueryProp.Name(obj)} est un projet, et un projet n'a pas de case Fini : il se clôt en l'archivant (archive), "
                + "ce qui est refusé tant qu'une de ses tâches est ouverte. Rien n'a bougé.");
        if (type != DevSpace.Types.Task)
            throw new InvalidOperationException(
                "Seule une tâche porte la case Fini ; un projet se clôt avec archive.");

        var payload = new JsonObject
        {
            ["properties"] = new JsonArray
            {
                new JsonObject { ["key"] = DevSpace.Props.Done, ["checkbox"] = value },
            },
        };

        JsonObject updated = await api.UpdateObjectAsync(id, payload, ct);

        DeckleAnytypeSource.Log.GestureCompleted("complete", Elapsed(started));

        string name = QueryProp.Name(updated);
        return value ? $"Tâche terminée : {name}" : $"Tâche rouverte : {name}";
    }

    public async Task<string> LinkAsync(string source, IReadOnlyList<string> targets, CancellationToken ct = default)
    {
        var started = DateTime.UtcNow;

        string sourceId = await resolver.ResolveAsync(source, typeKeys: null, NameMatch.Exact, ct);

        using var _ = await api.AcquireWriteScopeAsync("link", sourceId, ct);
        JsonObject sourceObj = await api.GetObjectAsync(sourceId, ct);
        string sourceType = QueryProp.TypeKey(sourceObj) ?? "";

        var byProp = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var collectionAdds = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var single = new HashSet<string>(StringComparer.Ordinal);
        foreach (string t in targets)
        {
            string targetId = await resolver.ResolveAsync(t, typeKeys: null, NameMatch.Exact, ct);
            JsonObject targetObj = await api.GetObjectAsync(targetId, ct);
            string targetType = QueryProp.TypeKey(targetObj) ?? "";

            LinkRoute? route = LinkRouteFor(sourceType, targetType);
            if (route is null)
                throw new InvalidOperationException(SupportedPairsError(sourceType, targetType));

            if (route.PropertyKey is { } propKey)
            {
                (byProp.TryGetValue(propKey, out var list) ? list : byProp[propKey] = []).Add(targetId);
                if (route.Single) single.Add(propKey);
            }
            if (route.AlsoCollection)
                (collectionAdds.TryGetValue(targetId, out var members) ? members : collectionAdds[targetId] = []).Add(sourceId);
        }

        var entries = new JsonArray();
        var leftCollections = new List<string>();
        int added = 0;
        foreach ((string propKey, List<string> ids) in byProp)
        {
            var current = QueryProp.ObjectRefs(sourceObj, propKey);
            var union = new List<string>(current);
            if (single.Contains(propKey))
            {
                List<string> wanted = ids.Distinct(StringComparer.Ordinal).ToList();
                if (wanted.Count > 1)
                    throw new InvalidOperationException(
                        $"Refusé : {QueryProp.Name(sourceObj)} ne peut avoir qu'une cible pour « {DevSpace.PropertyLabel(propKey) ?? propKey} », {wanted.Count} données. Rien n'a bougé.");
                if (propKey == DevSpace.Props.Epic)
                    leftCollections.AddRange(current.Where(id => id != wanted[0]));
                union = wanted;
                added += wanted.Count(id => !current.Contains(id));
            }
            else
                foreach (string id in ids)
                {
                    if (!union.Contains(id)) { union.Add(id); added++; }
                }

            var refs = new JsonArray();
            foreach (string id in union) refs.Add(id);
            entries.Add(new JsonObject { ["key"] = propKey, ["objects"] = refs });
        }

        if (entries.Count > 0)
            await api.UpdateObjectAsync(sourceId, new JsonObject { ["properties"] = entries }, ct);

        foreach (string collectionId in leftCollections)
            await api.RemoveFromCollectionAsync(collectionId, sourceId, ct);

        int collectionRequests = 0;
        foreach ((string collectionId, List<string> ids) in collectionAdds)
        {
            await api.AddToCollectionAsync(collectionId, ids.Distinct(StringComparer.Ordinal).ToArray(), ct);
            collectionRequests++;
        }

        DeckleAnytypeSource.Log.GestureCompleted("link", Elapsed(started));
        string collectionSuffix = collectionRequests > 0
            ? $", {collectionRequests} rattachement(s) collection demandé(s)"
            : "";
        return $"Lié : {QueryProp.Name(sourceObj)} → {targets.Count} cible(s), {added} ajout(s){collectionSuffix}.";
    }

    public async Task<string> UnlinkAsync(string source, IReadOnlyList<string> targets, CancellationToken ct = default)
    {
        var started = DateTime.UtcNow;

        string sourceId = await resolver.ResolveAsync(source, typeKeys: null, NameMatch.Exact, ct);

        using var _ = await api.AcquireWriteScopeAsync("unlink", sourceId, ct);
        JsonObject sourceObj = await api.GetObjectAsync(sourceId, ct);
        string sourceType = QueryProp.TypeKey(sourceObj) ?? "";

        var byProp = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        var collections = new List<string>();
        foreach (string t in targets)
        {
            string targetId = await resolver.ResolveAsync(t, typeKeys: null, NameMatch.Exact, ct);
            JsonObject targetObj = await api.GetObjectAsync(targetId, ct);
            string targetType = QueryProp.TypeKey(targetObj) ?? "";

            LinkRoute? route = LinkRouteFor(sourceType, targetType);
            if (route is null)
                throw new InvalidOperationException(SupportedPairsError(sourceType, targetType));

            if (route.PropertyKey is { } propKey)
                (byProp.TryGetValue(propKey, out var set) ? set : byProp[propKey] = new(StringComparer.Ordinal)).Add(targetId);
            if (route.AlsoCollection && !collections.Contains(targetId))
                collections.Add(targetId);
        }

        var entries = new JsonArray();
        int removed = 0;
        foreach ((string propKey, HashSet<string> ids) in byProp)
        {
            IReadOnlyList<string> current = QueryProp.ObjectRefs(sourceObj, propKey);
            var kept = current.Where(id => !ids.Contains(id)).ToList();
            if (kept.Count == current.Count) continue;

            if (kept.Count == 0 && MustKeepOne(sourceType, propKey) is { } why)
                throw new InvalidOperationException(
                    $"Refusé : {QueryProp.Name(sourceObj)} n'aurait plus aucun lien ({why}). "
                    + "Lie d'abord la bonne cible avec link, puis retire celle-ci. Rien n'a bougé.");

            removed += current.Count - kept.Count;
            var refs = new JsonArray();
            foreach (string id in kept) refs.Add(id);
            entries.Add(new JsonObject { ["key"] = propKey, ["objects"] = refs });
        }

        if (entries.Count > 0)
            await api.UpdateObjectAsync(sourceId, new JsonObject { ["properties"] = entries }, ct);

        foreach (string collectionId in collections)
            await api.RemoveFromCollectionAsync(collectionId, sourceId, ct);

        DeckleAnytypeSource.Log.GestureCompleted("unlink", Elapsed(started));
        string collectionSuffix = collections.Count > 0
            ? $", {collections.Count} retrait(s) de collection demandé(s)"
            : "";
        return $"Délié : {QueryProp.Name(sourceObj)} → {targets.Count} cible(s), {removed} retrait(s){collectionSuffix}.";
    }

    static string? MustKeepOne(string sourceType, string propKey) => (sourceType, propKey) switch
    {
        (DevSpace.Types.Task, DevSpace.Props.Projects) => "une tâche vit toujours dans un projet",
        (DevSpace.Types.Report, DevSpace.Props.Tasks) => "un rapport appartient toujours à une tâche",
        _ => null,
    };

    public async Task<string> UpdateAsync(string selector, string? name, JsonObject? properties, CancellationToken ct = default)
    {
        var started = DateTime.UtcNow;

        bool hasName = name is not null;
        if (hasName && string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Le nom ne peut pas être vide.", nameof(name));

        bool hasProps = properties is { Count: > 0 };
        if (!hasName && !hasProps)
            throw new ArgumentException(
                "Rien à mettre à jour : fournissez un nom, des propriétés, ou les deux.", nameof(properties));

        string id = AnytypeObjectId.Require(selector, "object");

        using var _ = await api.AcquireWriteScopeAsync("update", id, ct);
        JsonObject obj = await api.GetObjectAsync(id, ct);
        string objType = QueryProp.TypeKey(obj) ?? "";

        if (hasName && (objType == DevSpace.Types.Report || objType == DevSpace.Types.Idea))
            throw new InvalidOperationException(
                $"Le type {objType} tire son titre de la première ligne de son corps — " +
                "il n'a pas de nom propre à renommer. Édite le corps (replace_section) plutôt que de passer un nom.");

        var entries = new JsonArray();
        var applied = new List<string>();
        if (hasProps)
            foreach ((string nameOrKey, JsonNode? value) in properties!)
            {
                if (!DevSpace.TryResolveProperty(objType, nameOrKey, out string key, out string format))
                    throw new InvalidOperationException(
                        $"Propriété inconnue « {nameOrKey} » pour le type {objType}. " +
                        $"Connues : {string.Join(", ", DevSpace.PropertiesFor(objType).Select(p => p.Label))}.");

                if (key == DevSpace.Props.Status && objType != DevSpace.Types.Project)
                    throw new InvalidOperationException(
                        $"Refusé : l'état ne se tient que sur un projet ; {QueryProp.Name(obj)} est un objet {objType}. Rien n'a bougé.");
                if (key == DevSpace.Props.Epic)
                    throw new InvalidOperationException(
                        "Refusé : le lien d'un projet à son epic s'écrit avec link (la propriété et la collection ensemble). Rien n'a bougé.");

                JsonObject entry = await BuildEntryAsync(key, format, value, ct);

                if (key == DevSpace.Props.OrchestratedBy && entry["objects"] is JsonArray orchestrators)
                {
                    if (orchestrators.Count > 1)
                        throw new InvalidOperationException(
                            $"Refusé : {QueryProp.Name(obj)} n'a qu'un orchestrateur, {orchestrators.Count} donnés. Rien n'a bougé.");
                    if (orchestrators.Any(o => o?.GetValue<string>() == id))
                        throw new InvalidOperationException(
                            $"Refusé : {QueryProp.Name(obj)} ne peut pas s'orchestrer lui-même. Rien n'a bougé.");
                }

                if (entry["objects"] is JsonArray { Count: 0 } && MustKeepOne(objType, key) is { } why)
                    throw new InvalidOperationException(
                        $"Refusé : {QueryProp.Name(obj)} n'aurait plus aucun lien ({why}). "
                        + "Lie d'abord la bonne cible avec link, puis retire celle-ci. Rien n'a bougé.");
                if (key == DevSpace.Props.Archive && objType == DevSpace.Types.Project
                    && entry["checkbox"]?.GetValue<bool>() == true)
                    await RefuseIfOpenTasksAsync(id, obj, ct);

                entries.Add(entry);
                applied.Add(DevSpace.PropertyLabel(key) ?? key);
            }

        var payload = new JsonObject();
        if (hasName) payload["name"] = name;
        if (entries.Count > 0) payload["properties"] = entries;
        await api.UpdateObjectAsync(id, payload, ct);

        DeckleAnytypeSource.Log.GestureCompleted("update", Elapsed(started));

        if (hasName)
        {
            string suffix = applied.Count > 0 ? ", " + string.Join(", ", applied) : "";
            return $"Mis à jour : {QueryProp.Name(obj)} (renommé en « {name} »{suffix}).";
        }
        return $"Mis à jour : {QueryProp.Name(obj)} ({string.Join(", ", applied)}).";
    }

    public async Task<string> ArchiveAsync(string selector, bool value = true, CancellationToken ct = default)
    {
        var started = DateTime.UtcNow;

        string id = await resolver.ResolveAsync(selector, typeKeys: null, NameMatch.Exact, ct);

        using var _ = await api.AcquireWriteScopeAsync("archive", id, ct);
        JsonObject obj = await api.GetObjectAsync(id, ct);
        string objType = QueryProp.TypeKey(obj) ?? "";

        if (!DevSpace.PropertiesFor(objType).Any(p => p.Key == DevSpace.Props.Archive))
            throw new InvalidOperationException(
                $"Le type {objType} ne porte pas de case « Archivé » — rien à archiver.");

        if (value && objType == DevSpace.Types.Project)
            await RefuseIfOpenTasksAsync(id, obj, ct);

        var payload = new JsonObject
        {
            ["properties"] = new JsonArray
            {
                new JsonObject { ["key"] = DevSpace.Props.Archive, ["checkbox"] = value },
            },
        };
        JsonObject updated = await api.UpdateObjectAsync(id, payload, ct);

        DeckleAnytypeSource.Log.GestureCompleted("archive", Elapsed(started));

        string name = QueryProp.Name(updated);
        if (name.Length == 0) name = QueryProp.Name(obj);
        return value ? $"Archivé : {name}" : $"Désarchivé : {name}";
    }

    public async Task<string> ReplaceSectionAsync(
        string selector, string heading, string content, CancellationToken ct = default)
    {
        var started = DateTime.UtcNow;

        string id = await resolver.ResolveAsync(selector, typeKeys: null, NameMatch.Exact, ct);

        using var _ = await api.AcquireWriteScopeAsync("replace_section", id, ct);
        AnytypeV2ObjectDocument doc = await _reader.ReadAsync(id, ct: ct);
        string name = NameOf(doc, selector);

        BlockSections.Located found = BlockSections.Locate(doc.Blocks, heading);
        if (found.Outcome == BlockSections.Outcome.NotFound)
            throw new InvalidOperationException(
                $"Section « {heading} » introuvable dans {name}. Titres présents : {HeadingList(found.Headings)}.");
        if (found.Outcome == BlockSections.Outcome.Ambiguous)
            throw new InvalidOperationException(
                $"Section « {heading} » ambiguë dans {name} : {found.MatchCount} titres portent ce texte. " +
                "Renomme les doublons avant de l'éditer.");

        var ops = new List<AnytypeV2Op>(found.RootIds.Count + 1);
        foreach (string rootId in found.RootIds)
            ops.Add(AnytypeV2BlockOps.DeleteBlock(AnytypeV2BlockRef.ById(rootId), recursive: true));
        if (!string.IsNullOrWhiteSpace(content))
            ops.Add(AnytypeV2BlockOps.InsertMarkdown(
                AnytypeV2Placement.After(found.HeadingId), MarkdownBody.PrepareForWrite(content)));

        if (ops.Count > MaxBatchOps)
            throw new InvalidOperationException(
                $"Section « {heading} » trop longue pour {name} : {found.RootIds.Count} blocs à remplacer " +
                $"en une seule écriture atomique (maximum {MaxBatchOps - 1}). Rien n'a été écrit.");

        if (ops.Count > 0)
        {
            AnytypeV2WriteOptions? options = doc.ETag is not null
                ? new AnytypeV2WriteOptions { IfMatch = doc.ETag }
                : null;
            try
            {
                await _writer.ApplyObjectOpsAsync(id, ops, options, ct);
            }
            catch (AnytypeV2Exception ex) when (ex.IsStaleEtag)
            {
                throw new InvalidOperationException(
                    $"{name} a changé depuis la lecture : la section « {heading} » n'a pas été remplacée " +
                    "(l'écriture est atomique, rien n'a été écrit). Relance replace_section pour repartir de la version actuelle.");
            }
        }

        DeckleAnytypeSource.Log.GestureCompleted("replace_section", Elapsed(started));

        string? why = await VerifySectionAsync(id, heading, content, found.KeptHeadings, ct);
        return why is null
            ? $"Section « {heading} » remplacée dans {name} (vérifié)."
            : $"Section « {heading} » écrite dans {name}, mais vérification en échec : {why}.";
    }

    async Task<string?> VerifySectionAsync(
        string id, string heading, string content, IReadOnlyList<string> keptHeadings, CancellationToken ct)
    {
        string reread;
        try
        {
            AnytypeV2ObjectDocument md = await _reader.ReadAsync(
                id, new AnytypeV2ObjectReadOptions { Markdown = true }, ct);
            reread = md.Body["markdown"] is JsonValue value && value.TryGetValue(out string? text)
                ? text ?? ""
                : "";
        }
        catch (Exception ex) when (ex is HttpRequestException
            || ex is TaskCanceledException && !ct.IsCancellationRequested)
        {
            return "la relecture a échoué";
        }

        string seen = WithoutDividers(reread);
        bool intent = MarkdownBody.SectionContentMatches(seen, heading, WithoutDividers(content));

        var after = new HashSet<string>(MarkdownBody.HeadingTexts(seen), StringComparer.OrdinalIgnoreCase);
        bool guard = keptHeadings.Concat(MarkdownBody.HeadingTexts(content)).All(after.Contains);

        if (intent && guard) return null;
        return !guard ? "une autre section a disparu" : "le contenu relu ne correspond pas à l'intention";
    }

    static string WithoutDividers(string markdown)
        => string.Join('\n', markdown.Split('\n').Where(line => line.Trim() != "---"));

    static string NameOf(AnytypeV2ObjectDocument doc, string fallback)
        => doc.Properties?["name"] is JsonValue value
            && value.TryGetValue(out string? name)
            && !string.IsNullOrEmpty(name)
                ? name
                : fallback;

    public async Task<string> CreateIdeaAsync(string content, CancellationToken ct = default)
    {
        var started = DateTime.UtcNow;

        content = content.Trim();
        if (content.Length == 0)
            throw new ArgumentException("Une idée vide ne se note pas.", nameof(content));

        var payload = new JsonObject
        {
            ["type"] = DevSpace.Types.Idea,
            ["markdown"] = MarkdownBody.PrepareForWrite(content),
        };
        await _writer.CreateObjectAsync(payload, ct: ct);

        DeckleAnytypeSource.Log.GestureCompleted("create_idea", Elapsed(started));
        string first = MarkdownBody.FirstLine(content);
        return $"Idée notée : {(first.Length <= 80 ? first : FirstWords(first, 80))}";
    }

    async Task RefuseIfOpenTasksAsync(string projectId, JsonObject project, CancellationToken ct)
    {
        IReadOnlyList<string> open = await OpenTaskNamesAsync(projectId, ct);
        if (open.Count > 0)
            throw new InvalidOperationException(
                $"Refusé : {QueryProp.Name(project)} a encore {open.Count} tâche(s) ouverte(s), ni cochée(s) ni archivée(s). "
                + "Coche chacune (complete) si elle est faite, archive-la si elle est abandonnée, puis archive le projet. Rien n'a bougé.\n"
                + string.Join('\n', open.Select(n => $"[ ] {n}")));
    }

    async Task<IReadOnlyList<string>> OpenTaskNamesAsync(string projectId, CancellationToken ct)
    {
        IReadOnlyList<AnytypeV2SearchRow> tasks = await _searcher.SearchAllAsync(
            new AnytypeV2SearchRequest
            {
                Type = DevSpace.Types.Task,
                Filters = [AnytypeV2SearchFilter.In(DevSpace.Props.Projects, [projectId])],
                Fields = [DevSpace.Props.Done, DevSpace.Props.Archive],
            }, ct);

        return tasks
            .Where(t => !t.Properties.Checkbox(DevSpace.Props.Done) && !t.Properties.Checkbox(DevSpace.Props.Archive))
            .Select(t => t.Name.Length > 0 ? t.Name : t.Id)
            .ToList();
    }

    sealed record LinkRoute(string? PropertyKey, bool Single = false, bool AlsoCollection = false);

    static LinkRoute? LinkRouteFor(string sourceType, string targetType)
    {
        if (sourceType == DevSpace.Types.Task && targetType == DevSpace.Types.Project) return new(DevSpace.Props.Projects);
        if (sourceType == DevSpace.Types.Report && targetType == DevSpace.Types.Task) return new(DevSpace.Props.Tasks);
        if (sourceType == DevSpace.Types.Task && targetType == DevSpace.Types.Task)
            return new(DevSpace.Props.OrchestratedBy, Single: true);
        if (sourceType == DevSpace.Types.Project && targetType == DevSpace.Types.Project) return new(DevSpace.Props.DependsOn);
        if (sourceType == DevSpace.Types.Project && targetType == DevSpace.Types.Epic)
            return new(DevSpace.Props.Epic, Single: true, AlsoCollection: true);
        if (targetType is DevSpace.Types.Person or DevSpace.Types.Company
            && sourceType is DevSpace.Types.Project or DevSpace.Types.Task or DevSpace.Types.Report)
            return new(DevSpace.Props.Contacts);
        if (targetType == DevSpace.Types.Document
            && sourceType is DevSpace.Types.Project or DevSpace.Types.Task or DevSpace.Types.Epic or DevSpace.Types.Idea)
            return new(DevSpace.Props.Documents);
        if (sourceType == DevSpace.Types.Person && targetType == DevSpace.Types.Company)
            return new(DevSpace.Props.Company, Single: true);
        return null;
    }

    static string SupportedPairsError(string sourceType, string targetType) =>
        $"Lien non supporté : {sourceType} → {targetType}. " +
        "Paires supportées : task→project, task→task (Orchestré par), report→task(s), project→project, project→epic, "
        + "project, task ou report→person ou company, project, task, epic ou idea→document, person→company.";

    static string HeadingList(IReadOnlyList<string> headings)
        => headings.Count > 0 ? string.Join(", ", headings.Select(h => $"« {h} »")) : "(aucun)";

    async Task<JsonObject> BuildEntryAsync(string key, string format, JsonNode? value, CancellationToken ct) => format switch
    {
        "number"       => new JsonObject { ["key"] = key, ["number"] = AsNumber(value) },
        "checkbox"     => new JsonObject { ["key"] = key, ["checkbox"] = AsBool(value) },
        "select"       => new JsonObject { ["key"] = key, ["select"] = await ResolveTagAsync(key, AsString(value), ct) },
        "multi_select" => new JsonObject { ["key"] = key, ["multi_select"] = await MultiTagsAsync(key, value, ct) },
        "objects"      => new JsonObject { ["key"] = key, ["objects"] = AsStringArray(value) },
        "date"         => new JsonObject { ["key"] = key, ["date"] = AsDateOrClear(value) },
        "email"       => new JsonObject { ["key"] = key, ["email"] = AsString(value) },
        "phone"        => new JsonObject { ["key"] = key, ["phone"] = AsString(value) },
        "url"          => new JsonObject { ["key"] = key, ["url"] = AsString(value) },
        _              => new JsonObject { ["key"] = key, ["text"] = AsString(value) },
    };

    async Task<JsonArray> MultiTagsAsync(string key, JsonNode? value, CancellationToken ct)
    {
        var arr = new JsonArray();
        if (value is JsonArray src)
            foreach (JsonNode? n in src) arr.Add(await ResolveTagAsync(key, AsString(n), ct));
        else if (value is not null)
            arr.Add(await ResolveTagAsync(key, AsString(value), ct));
        return arr;
    }

    Task<string> ResolveTagAsync(string key, string value, CancellationToken ct) =>
        DevSpace.HasFrozenVocabulary(key)
            ? Task.FromResult(DevSpace.ResolveTag(key, value))
            : _liveTags.ResolveAsync(key, value, ct);

    static JsonArray AsStringArray(JsonNode? value)
    {
        var arr = new JsonArray();
        if (value is JsonArray src)
            foreach (JsonNode? n in src) { if (n is not null) arr.Add(AsString(n)); }
        else if (value is not null)
            arr.Add(AsString(value));
        return arr;
    }

    static string AsString(JsonNode? value) => value switch
    {
        null => "",
        JsonValue v when v.TryGetValue(out string? s) => s ?? "",
        _ => value.ToJsonString().Trim('"'),
    };

    static JsonNode? AsDateOrClear(JsonNode? value)
    {
        string date = AsString(value);
        return string.IsNullOrWhiteSpace(date) ? null : JsonValue.Create(date);
    }

    static double AsNumber(JsonNode? value) => value switch
    {
        JsonValue v when v.TryGetValue(out double d) => d,
        JsonValue v when v.TryGetValue(out string? s) && double.TryParse(s, out double p) => p,
        _ => 0,
    };

    static bool AsBool(JsonNode? value) => value switch
    {
        JsonValue v when v.TryGetValue(out bool b) => b,
        JsonValue v when v.TryGetValue(out string? s) && bool.TryParse(s, out bool p) => p,
        _ => false,
    };

    static string FirstWords(string content, int maxChars)
    {
        string head = content.Length <= maxChars ? content : content[..maxChars];
        int lastSpace = head.LastIndexOf(' ');
        if (lastSpace > 0) head = head[..lastSpace];
        return head.TrimEnd() + "…";
    }

    static double Elapsed(DateTime startUtc) => (DateTime.UtcNow - startUtc).TotalMilliseconds;
}

file static class QueryProp
{
    public static string Name(JsonObject obj)
    {
        string? name = obj["name"]?.GetValue<string>();
        if (!string.IsNullOrEmpty(name)) return name;
        return FirstLine(obj["snippet"]?.GetValue<string>());
    }

    public static string Snippet(JsonObject obj)
    {
        string? snippet = obj["snippet"]?.GetValue<string>();
        if (string.IsNullOrEmpty(snippet)) return "";

        var meaningful = MarkdownBody.Clean(snippet).Split('\n')
            .Where(l => !(MarkdownBody.TryChecklistLine(l, out _, out string label) && label.Length == 0))
            .ToList();
        if (meaningful.Count <= QueryGestures.PreviewLines) return string.Join('\n', meaningful);
        return string.Join('\n', meaningful.Take(QueryGestures.PreviewLines)) + " …";
    }

    public static string? TypeKey(JsonObject obj) => obj["type"]?["key"]?.GetValue<string>();

    public static IReadOnlyList<string> ObjectRefs(JsonObject obj, string key)
    {
        if (Prop(obj, key)?["objects"] is not JsonArray arr) return [];
        var ids = new List<string>(arr.Count);
        foreach (JsonNode? n in arr)
            if (n?.GetValue<string>() is { } id) ids.Add(id);
        return ids;
    }

    public static string? Render(JsonObject obj, string key)
    {
        JsonObject? p = Prop(obj, key);
        if (p is null) return null;

        if (p["text"] is JsonValue t) { string s = t.GetValue<string>(); return s.Length > 0 ? s : null; }
        if (p["number"] is JsonValue n) return n.GetValue<double>().ToString();
        if (p["checkbox"] is JsonValue c) return c.GetValue<bool>() ? "oui" : "non";
        if (p["date"] is JsonValue d) { string s = d.GetValue<string>(); return s.Length > 0 ? s : null; }
        if (p["select"] is { } sel) return SelectName(sel);
        if (p["multi_select"] is JsonArray ms) return ms.Count > 0 ? string.Join(", ", MultiNames(ms)) : null;
        if (p["objects"] is JsonArray o) return o.Count > 0 ? $"{o.Count} lien(s)" : null;
        return null;
    }

    static string? SelectName(JsonNode sel) => sel switch
    {
        JsonValue v => DevSpace.TagName(v.GetValue<string>()) ?? v.GetValue<string>(),
        JsonObject o => o["name"]?.GetValue<string>() ?? o["key"]?.GetValue<string>(),
        _ => null,
    };

    static IEnumerable<string> MultiNames(JsonArray ms)
    {
        foreach (JsonNode? n in ms)
        {
            string? name = n switch
            {
                JsonValue v => DevSpace.TagName(v.GetValue<string>()) ?? v.GetValue<string>(),
                JsonObject o => o["name"]?.GetValue<string>() ?? o["key"]?.GetValue<string>(),
                _ => null,
            };
            if (name is not null) yield return name;
        }
    }

    static JsonObject? Prop(JsonObject obj, string key)
    {
        if (obj["properties"] is not JsonArray props) return null;
        foreach (JsonNode? n in props)
            if (n is JsonObject p && p["key"]?.GetValue<string>() == key)
                return p;
        return null;
    }

    static string FirstLine(string? s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        int nl = s.IndexOf('\n');
        return nl < 0 ? s : s[..nl];
    }
}
